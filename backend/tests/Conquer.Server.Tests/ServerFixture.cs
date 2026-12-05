using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Configuration;

namespace Conquer.Server.Tests;

/// <summary>Testserver mit eigener SQLite-Datei; mehrere Instanzen auf derselben Datei simulieren einen Neustart.</summary>
public sealed class ConquerFactory(string databasePath, bool allowFixedSeed = true, string? webRoot = null,
    IReadOnlyDictionary<string, string?>? settings = null) : WebApplicationFactory<Program>
{
    public string DatabasePath { get; } = databasePath;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Conquer"] = $"Data Source={DatabasePath};Pooling=False",
            ["Conquer:AllowFixedSeed"] = allowFixedSeed ? "true" : "false",
            ["Conquer:WebRoot"] = webRoot,
            // Tests spielen viele Aktionen in kurzer Zeit; die Begrenzung selbst prüft MaintenanceTests mit kleinen Werten.
            ["Conquer:CallsPerSecond"] = "100000",
            ["Conquer:CreateGamesPerMinute"] = "100000",
            ["Conquer:ConnectionsPerMinute"] = "100000",
            ["Conquer:AiActionDelayMs"] = "0",
            ["Conquer:AiBattleDelayMs"] = "0",
            ["Conquer:AiPlaceDelayMs"] = "0",
        };
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            values[key] = value;
        }

        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(values));
    }

    public async Task<HubConnection> ConnectAsync(string hub = "hubs/game")
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(Server.BaseAddress, hub), o =>
            {
                o.HttpMessageHandlerFactory = _ => Server.CreateHandler();
                o.Transports = HttpTransportType.LongPolling;
            })
            .Build();
        await connection.StartAsync();
        return connection;
    }

    public static string NewDatabasePath() => Path.Combine(Path.GetTempPath(), $"conquer-test-{Guid.NewGuid():N}.db");
}

/// <summary>Hilfen für Hub-Aufrufe mit JSON-Antworten.</summary>
internal static class Hub
{
    public static readonly object[] ThreeSeats =
    [
        new { name = "Anna", kind = "human", colorId = 1 },
        new { name = "Ben", kind = "human", colorId = 2 },
        new { name = "Cem", kind = "human", colorId = 3 },
    ];

    public static async Task<(Guid GameId, string[] Tokens)> CreateAsync(HubConnection c, ulong? seed = 42)
    {
        var response = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = ThreeSeats, seed });
        Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
        return (response.GetProperty("gameId").GetGuid(), [.. response.GetProperty("tokens").EnumerateArray().Select(t => t.GetString()!)]);
    }

    public static Task<JsonElement> AttachAsync(HubConnection c, Guid gameId, params string[] tokens) =>
        c.InvokeAsync<JsonElement>("Attach", gameId, tokens);

    public static Task<JsonElement> SubmitAsync(HubConnection c, Guid gameId, int seat, long version, object action, Guid? actionId = null) =>
        c.InvokeAsync<JsonElement>("SubmitAction", gameId, seat, actionId ?? Guid.NewGuid(), version, action);

    /// <summary>Setzen auf das erste eigene Land des aktiven Spielers laut Sicht.</summary>
    public static (int Seat, object Action) PlaceFirst(JsonElement view)
    {
        var current = view.GetProperty("currentPlayer").GetInt32();
        var territory = view.GetProperty("territories").EnumerateArray().First(t => t.GetProperty("owner").GetInt32() == current).GetProperty("id").GetString()!;
        return (current, new { type = "placeArmies", territoryId = territory, count = view.GetProperty("placementQuota").GetInt32() });
    }
}
