using System.Collections.Immutable;
using System.Net;
using System.Text.Json;
using Conquer.Application.Games;
using Conquer.Engine.Rules;
using Conquer.Engine.State;
using Conquer.Server.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace Conquer.Server.Tests;

/// <summary>Hub Ende-zu-Ende ohne Browser (TEST_STRATEGY: Server-Integration), SQLite-Datei je Test.</summary>
public sealed class GameHubTests : IAsyncDisposable
{
    private readonly ConquerFactory _factory = new(ConquerFactory.NewDatabasePath());

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        TryDelete(_factory.DatabasePath);
    }

    [Fact]
    public void HotseatDefenderChoosesDiceLikeOnline()
    {
        // E-50: auch am gemeinsamen Gerät wählt ein menschlicher Verteidiger selbst (GR-A-08)
        Assert.Equal(DefenderDiceRule.Manual, new GameOptionsDto().ToRuleSet().DefenderDice);
    }

    [Fact]
    public async Task MapAndThemeEndpointsServeData()
    {
        using var client = _factory.CreateClient();

        using var map = JsonDocument.Parse(await client.GetStringAsync(new Uri("/api/maps/classic", UriKind.Relative)));
        using var colors = JsonDocument.Parse(await client.GetStringAsync(new Uri("/api/themes/classic/colors", UriKind.Relative)));
        using var missing = await client.GetAsync(new Uri("/api/maps/atlantis", UriKind.Relative));
        using var antike = JsonDocument.Parse(await client.GetStringAsync(new Uri("/api/maps/antike", UriKind.Relative)));
        Assert.Equal("antike", antike.RootElement.GetProperty("id").GetString());

        Assert.Equal(42, map.RootElement.GetProperty("logic").GetProperty("territories").GetArrayLength());
        Assert.Equal(42, map.RootElement.GetProperty("geometry").GetProperty("territories").EnumerateObject().Count());
        Assert.Equal(6, colors.RootElement.GetProperty("colors").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task LocalGame_CreateAttachSubmitAndReceiveStateChanged()
    {
        await using var c = await _factory.ConnectAsync();
        var changes = new List<JsonElement>();
        var received = new TaskCompletionSource();
        c.On<JsonElement>(GameHub.StateChanged, m =>
        {
            changes.Add(m);
            received.TrySetResult();
        });

        var (gameId, tokens) = await Hub.CreateAsync(c);
        var attach = await Hub.AttachAsync(c, gameId, tokens);
        Assert.True(attach.GetProperty("ok").GetBoolean());
        Assert.Equal([0, 1, 2], attach.GetProperty("seats").EnumerateArray().Select(s => s.GetInt32()));
        var view = attach.GetProperty("view");
        Assert.Equal(0, view.GetProperty("version").GetInt64());
        Assert.Equal("initialPlacement", view.GetProperty("phase").GetString());
        Assert.Equal(view.GetProperty("currentPlayer").GetInt32(), view.GetProperty("viewer").GetInt32()); // Hotseat: aktiver Sitz

        var (seat, action) = Hub.PlaceFirst(view);
        var result = await Hub.SubmitAsync(c, gameId, seat, 0, action);

        Assert.True(result.GetProperty("accepted").GetBoolean(), result.ToString());
        Assert.Equal(1, result.GetProperty("version").GetInt64());
        await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var change = Assert.Single(changes);
        Assert.Equal(1, change.GetProperty("version").GetInt64());
        Assert.Contains(change.GetProperty("events").EnumerateArray(), e => e.GetProperty("type").GetString() == "armiesPlaced");
        Assert.Equal(change.GetProperty("view").GetProperty("currentPlayer").GetInt32(), change.GetProperty("view").GetProperty("viewer").GetInt32());
    }

    [Fact]
    public async Task Submit_StaleVersionAndInvalidActionAreRejected()
    {
        await using var c = await _factory.ConnectAsync();
        var (gameId, tokens) = await Hub.CreateAsync(c);
        var view = (await Hub.AttachAsync(c, gameId, tokens)).GetProperty("view");
        var (seat, action) = Hub.PlaceFirst(view);

        var stale = await Hub.SubmitAsync(c, gameId, seat, 5, action);
        var defenderChoice = await Hub.SubmitAsync(c, gameId, seat, 0, new { type = "attack", from = "alaska", to = "kamchatka", dice = 1, defenderDice = 1 });
        var unknown = await Hub.SubmitAsync(c, gameId, seat, 0, new { type = "teleport" });
        var engine = await Hub.SubmitAsync(c, gameId, seat, 0, new { type = "endTurn" });

        Assert.Equal(SessionErrors.StaleVersion, stale.GetProperty("errorCode").GetString());
        Assert.Equal(SessionErrors.InvalidAction, defenderChoice.GetProperty("errorCode").GetString());
        Assert.Equal(SessionErrors.InvalidAction, unknown.GetProperty("errorCode").GetString());
        Assert.Equal("action.wrongPhase", engine.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Submit_SameActionIdIsAppliedOnce()
    {
        await using var c = await _factory.ConnectAsync();
        var (gameId, tokens) = await Hub.CreateAsync(c);
        var view = (await Hub.AttachAsync(c, gameId, tokens)).GetProperty("view");
        var (seat, action) = Hub.PlaceFirst(view);
        var id = Guid.NewGuid();

        var first = await Hub.SubmitAsync(c, gameId, seat, 0, action, id);
        var again = await Hub.SubmitAsync(c, gameId, seat, 0, action, id);
        var snapshot = await c.InvokeAsync<JsonElement>("GetSnapshot", gameId);

        Assert.True(first.GetProperty("accepted").GetBoolean());
        Assert.True(again.GetProperty("accepted").GetBoolean());
        Assert.Equal(1, again.GetProperty("version").GetInt64());
        Assert.Equal(1, snapshot.GetProperty("version").GetInt64());
    }

    [Fact]
    public async Task Authorization_TokenOnlyGrantsItsSeat()
    {
        await using var owner = await _factory.ConnectAsync();
        await using var other = await _factory.ConnectAsync();
        var (gameId, tokens) = await Hub.CreateAsync(owner);
        var view = (await Hub.AttachAsync(owner, gameId, tokens)).GetProperty("view");
        var (seat, action) = Hub.PlaceFirst(view);
        var otherSeat = (seat + 1) % 3;

        var attachOther = await Hub.AttachAsync(other, gameId, tokens[otherSeat]);
        var denied = await Hub.SubmitAsync(other, gameId, seat, 0, action);
        var wrongToken = await Hub.AttachAsync(other, gameId, "falsch");
        await using var stranger = await _factory.ConnectAsync();
        var notAttached = await Hub.SubmitAsync(stranger, gameId, seat, 0, action);

        Assert.Equal([otherSeat], attachOther.GetProperty("seats").EnumerateArray().Select(s => s.GetInt32()));
        Assert.Equal(otherSeat, attachOther.GetProperty("view").GetProperty("viewer").GetInt32()); // eigene Sicht, nicht die des Aktiven
        Assert.Equal(SessionErrors.NotAuthorized, denied.GetProperty("errorCode").GetString());
        Assert.False(wrongToken.GetProperty("ok").GetBoolean());
        Assert.Equal(SessionErrors.NotAuthorized, notAttached.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Views_NeverContainHiddenServerState()
    {
        await using var c = await _factory.ConnectAsync();
        var (gameId, tokens) = await Hub.CreateAsync(c);
        var attach = await Hub.AttachAsync(c, gameId, tokens);
        var raw = attach.GetRawText();

        Assert.DoesNotContain("random", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("drawPile\"", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("tokenHash", raw, StringComparison.OrdinalIgnoreCase);
        foreach (var token in tokens)
        {
            Assert.DoesNotContain(token, raw, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task UnknownGameIsReported()
    {
        await using var c = await _factory.ConnectAsync();

        var attach = await Hub.AttachAsync(c, Guid.NewGuid(), "x");

        Assert.Equal(SessionErrors.UnknownGame, attach.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Restart_GameContinuesFromSqliteSnapshot()
    {
        Guid gameId;
        string[] tokens;
        long version;
        await using (var c = await _factory.ConnectAsync())
        {
            (gameId, tokens) = await Hub.CreateAsync(c);
            var view = (await Hub.AttachAsync(c, gameId, tokens)).GetProperty("view");
            for (var i = 0; i < 5; i++)
            {
                var (seat, action) = Hub.PlaceFirst(view);
                var r = await Hub.SubmitAsync(c, gameId, seat, view.GetProperty("version").GetInt64(), action);
                Assert.True(r.GetProperty("accepted").GetBoolean());
                view = await c.InvokeAsync<JsonElement>("GetSnapshot", gameId);
            }

            version = view.GetProperty("version").GetInt64();
        }

        await using var restarted = new ConquerFactory(_factory.DatabasePath);
        await using var c2 = await restarted.ConnectAsync();
        var resumed = await Hub.AttachAsync(c2, gameId, tokens);

        Assert.True(resumed.GetProperty("ok").GetBoolean());
        Assert.Equal(version, resumed.GetProperty("view").GetProperty("version").GetInt64());
        var (s2, a2) = Hub.PlaceFirst(resumed.GetProperty("view"));
        Assert.True((await Hub.SubmitAsync(c2, gameId, s2, version, a2)).GetProperty("accepted").GetBoolean());
    }

    [Fact]
    public async Task DiceStyle_IsValidatedSurvivesRestartAndOldDatabasesAreUpgraded()
    {
        // F-67: Würfelstil je Sitz, geprüft vom Server, in der Sicht für alle sichtbar, nach Neustart erhalten
        Guid gameId;
        string[] tokens;
        await using (var c = await _factory.ConnectAsync())
        {
            var bad = await c.InvokeAsync<JsonElement>("CreateGame", new
            {
                seats = new object[] { new { name = "Anna", kind = "human", colorId = 1, dice = "solid red" }, new { name = "Ben", kind = "human", colorId = 2 } },
            });
            Assert.Equal(DiceStyle.Invalid, bad.GetProperty("errorCode").GetString());

            var badPattern = await c.InvokeAsync<JsonElement>("CreateGame", new
            {
                seats = new object[] { new { name = "Anna", kind = "human", colorId = 1, pattern = "zebra" }, new { name = "Ben", kind = "human", colorId = 2 } },
            });
            Assert.Equal(MapPattern.Invalid, badPattern.GetProperty("errorCode").GetString());

            var created = await c.InvokeAsync<JsonElement>("CreateGame", new
            {
                seats = new object[] { new { name = "Anna", kind = "human", colorId = 1, dice = "marble #2e6fb0", pattern = "wave" }, new { name = "Ben", kind = "human", colorId = 2 } },
            });
            gameId = created.GetProperty("gameId").GetGuid();
            tokens = [.. created.GetProperty("tokens").EnumerateArray().Select(t => t.GetString()!)];
        }

        await using var restarted = new ConquerFactory(_factory.DatabasePath);
        await using var c2 = await restarted.ConnectAsync();
        var players = (await Hub.AttachAsync(c2, gameId, tokens)).GetProperty("view").GetProperty("players");
        Assert.Equal("marble #2e6fb0", players[0].GetProperty("dice").GetString());
        Assert.Equal(JsonValueKind.Null, players[1].GetProperty("dice").ValueKind);
        Assert.Equal("wave", players[0].GetProperty("pattern").GetString()); // F-70: Muster überlebt den Neustart
        Assert.Equal(JsonValueKind.Null, players[1].GetProperty("pattern").ValueKind);

        // Datei aus der Zeit vor F-67 und vor den Migrationen (EnsureCreated): Spalte und Historie fehlen, der Start
        // ergänzt die Spalte, trägt InitialCreate ein, und die Partie bleibt ladbar
        await using (var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_factory.DatabasePath};Pooling=False"))
        {
            await db.OpenAsync();
            await using var drop = db.CreateCommand();
            drop.CommandText = "ALTER TABLE Seats DROP COLUMN DiceStyle; ALTER TABLE Seats DROP COLUMN Pattern; DROP TABLE __EFMigrationsHistory;";
            await drop.ExecuteNonQueryAsync();
        }

        await using var upgraded = new ConquerFactory(_factory.DatabasePath);
        await using var c3 = await upgraded.ConnectAsync();
        Assert.True((await Hub.AttachAsync(c3, gameId, tokens)).GetProperty("ok").GetBoolean());
        await using (var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_factory.DatabasePath};Pooling=False"))
        {
            await db.OpenAsync();
            await using var history = db.CreateCommand();
            history.CommandText = "SELECT group_concat(MigrationId, ' ') FROM (SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId)";
            var applied = (string)(await history.ExecuteScalarAsync())!;
            Assert.Contains("_InitialCreate", applied, StringComparison.Ordinal); // übernommen
            Assert.Contains("_AddSeatPattern", applied, StringComparison.Ordinal); // danach per Migration ergänzt
        }
    }

    [Fact]
    public async Task CreateGame_AppliesTheSelectableRuleOptions()
    {
        // E-12: Siegbedingung, Kartenwerte und Joker sind im Setup wählbar; die Sicht nennt sie und die eigene Mission.
        await using var c = await _factory.ConnectAsync();
        var created = await c.InvokeAsync<JsonElement>("CreateGame",
            new { seats = Hub.ThreeSeats, seed = 3, options = new { victory = "missions", cardValues = "fixed", jokers = "classic", fortify = "unlimited" } });
        Assert.True(created.GetProperty("ok").GetBoolean(), created.ToString());
        var gameId = created.GetProperty("gameId").GetGuid();
        var tokens = created.GetProperty("tokens").EnumerateArray().Select(t => t.GetString()!).ToArray();

        var view = (await Hub.AttachAsync(c, gameId, tokens[0])).GetProperty("view");

        var rules = view.GetProperty("rules");
        Assert.Equal("missions", rules.GetProperty("victory").GetString());
        Assert.Equal("fixed", rules.GetProperty("cardValues").GetString());
        Assert.Equal("classic", rules.GetProperty("jokers").GetString());
        Assert.Equal("unlimited", rules.GetProperty("fortify").GetString()); // E-3, Schritt 14.1
        Assert.Equal(JsonValueKind.Number, view.GetProperty("mission").GetProperty("missionId").ValueKind);
        Assert.Equal(JsonValueKind.Null, view.GetProperty("nextTradeValue").ValueKind);
        Assert.Equal(44, view.GetProperty("drawPileCount").GetInt32());
    }

    [Fact]
    public async Task CreateGame_UsesTheChosenMapAndRejectsUnknownOnes()
    {
        await using var c = await _factory.ConnectAsync();
        var ok = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = Hub.ThreeSeats, seed = 3, options = new { map = "antike" } });
        Assert.True(ok.GetProperty("ok").GetBoolean(), ok.ToString());
        var tokens = ok.GetProperty("tokens").EnumerateArray().Select(t => t.GetString()!).ToArray();
        var view = (await Hub.AttachAsync(c, ok.GetProperty("gameId").GetGuid(), tokens[0])).GetProperty("view");
        Assert.Contains("antike", view.ToString());

        foreach (var map in new[] { "atlantis", null })
        {
            var bad = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = Hub.ThreeSeats, options = new { map } });
            Assert.Equal("game.unknownMap", bad.GetProperty("errorCode").GetString());
        }
    }

    [Fact]
    public async Task CreateGame_WithoutOptionsUsesMissionsAndRejectsOtherOptions()
    {
        await using var c = await _factory.ConnectAsync();
        var (gameId, tokens) = await Hub.CreateAsync(c);
        var view = (await Hub.AttachAsync(c, gameId, tokens[0])).GetProperty("view");
        Assert.Equal("missions", view.GetProperty("rules").GetProperty("victory").GetString());
        Assert.Equal(JsonValueKind.Object, view.GetProperty("mission").ValueKind);

        // Nicht wählbare Optionen (z. B. manuelle Verteidigung) gibt es im Protokoll nicht: Bindung schlägt fehl
        await Assert.ThrowsAsync<HubException>(() => c.InvokeAsync<JsonElement>("CreateGame",
            new { seats = Hub.ThreeSeats, options = new { defenderDice = "manual" } }));

        // Gegenprobe: dieselbe Anfrage mit gültigen Optionen wird angenommen
        var ok = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = Hub.ThreeSeats, options = new { victory = "worldDomination" } });
        Assert.True(ok.GetProperty("ok").GetBoolean(), ok.ToString());

        // Zahlen außerhalb der Enum werden vom Aufbau abgelehnt, statt eine unspielbare Partie anzulegen
        var numeric = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = Hub.ThreeSeats, options = new { cardValues = 7 } });
        Assert.False(numeric.GetProperty("ok").GetBoolean());
        Assert.Equal("setup.unsupportedRule", numeric.GetProperty("errorCode").GetString());
        var fortify = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = Hub.ThreeSeats, options = new { fortify = 9 } });
        Assert.Equal("setup.unsupportedRule", fortify.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task CreateGame_WithNeutralArmyAddsANeutralSeatWithoutToken()
    {
        // GR-G-07 (E-21): nur bei 2 Spielern; der neutrale Sitz erscheint in der Sicht, bekommt aber kein Token
        await using var c = await _factory.ConnectAsync();
        var seats = new[] { new { name = "Anna", kind = "human", colorId = 1 }, new { name = "Ben", kind = "human", colorId = 2 } };
        var created = await c.InvokeAsync<JsonElement>("CreateGame", new { seats, seed = 3, options = new { twoPlayer = "neutralArmy" } });
        Assert.True(created.GetProperty("ok").GetBoolean(), created.ToString());
        Assert.Equal(2, created.GetProperty("tokens").GetArrayLength());

        var view = (await Hub.AttachAsync(c, created.GetProperty("gameId").GetGuid(), created.GetProperty("tokens")[0].GetString()!)).GetProperty("view");
        var players = view.GetProperty("players").EnumerateArray().ToList();
        Assert.Equal(3, players.Count);
        Assert.Equal(("Neutral", "neutral", 0), (players[2].GetProperty("name").GetString(), players[2].GetProperty("kind").GetString(), players[2].GetProperty("colorId").GetInt32()));
        Assert.Equal("neutralArmy", view.GetProperty("rules").GetProperty("twoPlayer").GetString());
        Assert.DoesNotContain(2, view.GetProperty("turnOrder").EnumerateArray().Select(x => x.GetInt32()));

        var three = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = Hub.ThreeSeats, options = new { twoPlayer = "neutralArmy" } });
        Assert.Equal("setup.playerCount", three.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task FixedSeedIsOnlyAllowedWhenConfigured()
    {
        await using var strict = new ConquerFactory(ConquerFactory.NewDatabasePath(), allowFixedSeed: false);
        await using var c = await strict.ConnectAsync();

        var withSeed = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = Hub.ThreeSeats, seed = 1 });
        var withoutSeed = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = Hub.ThreeSeats });

        Assert.Equal("game.fixedSeedNotAllowed", withSeed.GetProperty("errorCode").GetString());
        Assert.True(withoutSeed.GetProperty("ok").GetBoolean());
        await strict.DisposeAsync();
        TryDelete(strict.DatabasePath);
    }

    [Fact]
    public async Task CreateGame_InvalidSeatsAreRejected()
    {
        await using var c = await _factory.ConnectAsync();

        var one = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = new[] { new { name = "A", kind = "human", colorId = 1 } } });
        var longName = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = new[] { new { name = new string('x', 16), kind = "human", colorId = 1 }, new { name = "B", kind = "human", colorId = 2 } } });

        Assert.Equal("setup.playerCount", one.GetProperty("errorCode").GetString());
        Assert.Equal("game.invalidName", longName.GetProperty("errorCode").GetString());
    }

    [Theory]
    [InlineData(new[] { 0, 1, 2 }, 1, 1)]  // Hotseat: aktiver Sitz
    [InlineData(new[] { 0, 2 }, 1, null)]  // mehrere Sitze, keiner am Zug (z. B. KI zieht): Zuschauersicht (Review #35)
    [InlineData(new[] { 2 }, 1, 2)]        // genau ein Sitz (online): immer die eigene Sicht
    [InlineData(new[] { 2 }, 2, 2)]
    public void ViewerFor_PrefersActiveSeat(int[] seats, int current, int? expected)
    {
        var state = TestState(current);

        Assert.Equal(expected, GameHub.ViewerFor(state, [.. seats]));
    }

    private static GameState TestState(int current)
    {
        var map = Engine.Maps.MapLoader.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "maps", "classic", "map.json")));
        var state = Engine.Setup.GameSetup.Create(map, [new(SeatKind.Human, 1), new(SeatKind.Human, 2), new(SeatKind.Human, 3)], Engine.Rules.RuleSet.Classic, 1).Value.State;
        return state with { TurnOrder = [0, 1, 2], TurnIndex = current };
    }

    internal static void TryDelete(string path)
    {
        foreach (var file in new[] { path, path + "-shm", path + "-wal" })
        {
            try
            {
                File.Delete(file);
            }
            catch (IOException)
            {
                // Datei noch geöffnet: Temp-Verzeichnis räumt später auf
            }
        }
    }
}
