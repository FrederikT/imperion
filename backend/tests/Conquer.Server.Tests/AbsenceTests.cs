using System.Collections.Concurrent;
using System.Text.Json;
using Conquer.Server.Hubs;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Conquer.Server.Tests;

/// <summary>
/// Sitzübernahme durch die KI bei Abwesenheit (F-55). Die Wartezeit läuft über eine steuerbare Uhr (Review #51:
/// deterministisch statt echter Sekunden); kurze echte Wartezeiten lassen nur die Hintergrundprüfung laufen.
/// </summary>
public sealed class AbsenceTests : IAsyncDisposable
{
    private const int Wait = 90;

    private static readonly object[] TwoHumans =
    [
        new { name = "Anna", kind = "human", colorId = 1 },
        new { name = "Ben", kind = "human", colorId = 2 },
    ];

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
    private readonly ConquerFactory _base = new(ConquerFactory.NewDatabasePath(),
        settings: new Dictionary<string, string?> { ["Conquer:AbsentTurnSeconds"] = Wait.ToString(System.Globalization.CultureInfo.InvariantCulture) });
    private readonly Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> _factory;

    public AbsenceTests() =>
        _factory = _base.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(_clock)));

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        await _base.DisposeAsync();
        GameHubTests.TryDelete(_base.DatabasePath);
    }

    private async Task<HubConnection> ConnectAsync()
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, "hubs/game"), o =>
            {
                o.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                o.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
            })
            .Build();
        await connection.StartAsync();
        return connection;
    }

    /// <summary>Lässt die Hintergrundprüfung (Task.Run) laufen, bevor die Uhr weiterläuft.</summary>
    private static Task Settle() => Task.Delay(300);

    private async Task Advance(int seconds)
    {
        await Settle();
        _clock.Advance(TimeSpan.FromSeconds(seconds));
        await Settle();
    }

    /// <summary>Legt eine Partie für zwei Menschen an und liefert Tokens und den Sitz am Zug.</summary>
    private async Task<(Guid GameId, string[] Tokens, int Current)> CreateAsync()
    {
        await using var c = await ConnectAsync();
        var created = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = TwoHumans, seed = 11UL });
        var gameId = created.GetProperty("gameId").GetGuid();
        string[] tokens = [.. created.GetProperty("tokens").EnumerateArray().Select(t => t.GetString()!)];
        await using var probe = await ConnectAsync();
        var view = (await Hub.AttachAsync(probe, gameId, tokens)).GetProperty("view");
        return (gameId, tokens, view.GetProperty("currentPlayer").GetInt32());
    }

    private static ConcurrentQueue<JsonElement> Collect(HubConnection c)
    {
        var messages = new ConcurrentQueue<JsonElement>();
        c.On<JsonElement>(GameHub.SeatSubstituted, messages.Enqueue);
        return messages;
    }

    [Fact]
    public async Task TheAiPlaysTheTurnOfAnAbsentHumanAfterTheFullWait()
    {
        var (gameId, tokens, current) = await CreateAsync();
        await using var waiting = await ConnectAsync();
        var messages = Collect(waiting);
        await Hub.AttachAsync(waiting, gameId, tokens[1 - current]);

        await Advance(Wait - 1);
        Assert.Empty(messages);

        await Advance(2);
        var message = await WaitForAsync(messages, m => m.GetProperty("active").GetBoolean());
        Assert.Equal(current, message.GetProperty("seat").GetInt32());
        await Settle();
        var view = await waiting.InvokeAsync<JsonElement>("GetSnapshot", gameId);
        Assert.True(view.GetProperty("version").GetInt64() > 0); // die KI hat für den Abwesenden gesetzt
    }

    [Fact]
    public async Task ReturningCancelsTheWaitAndLeavingAgainStartsItAnew()
    {
        var (gameId, tokens, current) = await CreateAsync();
        await using var waiting = await ConnectAsync();
        var messages = Collect(waiting);
        await Hub.AttachAsync(waiting, gameId, tokens[1 - current]);

        await Advance(30);
        var back = await ConnectAsync();
        await Hub.AttachAsync(back, gameId, tokens[current]); // zurück: Wartezeit abgebrochen
        await Advance(Wait);
        Assert.Empty(messages);

        await back.DisposeAsync(); // erneut weg: neue Wartezeit ab jetzt (nicht die alte, Review #51)
        await Advance(Wait - 1);
        Assert.Empty(messages);
        await Advance(2);
        await WaitForAsync(messages, m => m.GetProperty("active").GetBoolean());
    }

    [Fact]
    public async Task ReturningDuringTheSubstitutionEndsItForEveryone()
    {
        var (gameId, tokens, current) = await CreateAsync();
        await using var waiting = await ConnectAsync();
        var messages = Collect(waiting);
        await Hub.AttachAsync(waiting, gameId, tokens[1 - current]);
        await Advance(Wait + 1);
        await WaitForAsync(messages, m => m.GetProperty("active").GetBoolean());

        await using var back = await ConnectAsync();
        await Hub.AttachAsync(back, gameId, tokens[current]);

        // In der Startaufstellung gilt die Vertretung über die Setzrunden; die Rückkehr beendet sie mit Meldung
        var ended = await WaitForAsync(messages, m => !m.GetProperty("active").GetBoolean());
        Assert.Equal(current, ended.GetProperty("seat").GetInt32());
    }

    [Fact]
    public async Task TwoAbsentPlayersAreEachTakenOverAfterTheirOwnWait()
    {
        await using var c = await ConnectAsync();
        var created = await c.InvokeAsync<JsonElement>("CreateGame", new
        {
            seats = new object[]
            {
                new { name = "Anna", kind = "human", colorId = 1 },
                new { name = "Ben", kind = "human", colorId = 2 },
                new { name = "Cem", kind = "human", colorId = 3 },
            },
            seed = 5UL,
        });
        var gameId = created.GetProperty("gameId").GetGuid();
        string[] tokens = [.. created.GetProperty("tokens").EnumerateArray().Select(t => t.GetString()!)];
        await using var waiting = await ConnectAsync(); // nur Sitz 0 ist da, 1 und 2 fehlen
        var messages = Collect(waiting);
        await Hub.AttachAsync(waiting, gameId, tokens[0]);

        for (var i = 0; i < 20 && messages.Where(m => m.GetProperty("active").GetBoolean()).Select(m => m.GetProperty("seat").GetInt32()).Distinct().Count() < 2; i++)
        {
            var view = await waiting.InvokeAsync<JsonElement>("GetSnapshot", gameId);
            if (view.GetProperty("currentPlayer").GetInt32() == 0)
            {
                var (seat, action) = Hub.PlaceFirst(view);
                await Hub.SubmitAsync(waiting, gameId, seat, view.GetProperty("version").GetInt64(), action);
                await Settle();
                continue;
            }

            var before = messages.Count;
            await Advance(Wait - 1);
            Assert.Equal(before, messages.Count); // nie vor Ablauf der vollen Wartezeit (keine veraltete Wartezeit, Review #51)
            await Advance(2);
        }

        var taken = messages.Where(m => m.GetProperty("active").GetBoolean()).Select(m => m.GetProperty("seat").GetInt32()).Distinct().Order();
        Assert.Equal([1, 2], taken);
    }

    [Fact]
    public async Task NothingIsTakenOverInHotseatOrWhenThePlayerIsPresent()
    {
        var (gameId, tokens, _) = await CreateAsync();
        await using var device = await ConnectAsync();
        var messages = Collect(device);
        await Hub.AttachAsync(device, gameId, tokens); // ein Gerät hält alle Sitze

        await Advance(Wait * 3);

        Assert.Empty(messages);
        var view = await device.InvokeAsync<JsonElement>("GetSnapshot", gameId);
        Assert.Equal(0, view.GetProperty("version").GetInt64());
    }

    private static async Task<JsonElement> WaitForAsync(ConcurrentQueue<JsonElement> messages, Func<JsonElement, bool> match)
    {
        for (var i = 0; i < 100; i++)
        {
            var found = messages.FirstOrDefault(match);
            if (found.ValueKind != JsonValueKind.Undefined)
            {
                return found;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("Erwartete Meldung SeatSubstituted kam nicht.");
    }
}
