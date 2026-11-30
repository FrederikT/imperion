using System.Text.Json;
using Conquer.Server.Hubs;
using Microsoft.AspNetCore.SignalR.Client;

namespace Conquer.Server.Tests;

/// <summary>Sitzübernahme durch die KI bei Abwesenheit (F-55).</summary>
public sealed class AbsenceTests : IAsyncDisposable
{
    private static readonly object[] TwoHumans =
    [
        new { name = "Anna", kind = "human", colorId = 1 },
        new { name = "Ben", kind = "human", colorId = 2 },
    ];

    private readonly ConquerFactory _factory = new(ConquerFactory.NewDatabasePath(),
        settings: new Dictionary<string, string?> { ["Conquer:AbsentTurnSeconds"] = "1" });

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        GameHubTests.TryDelete(_factory.DatabasePath);
    }

    /// <summary>Legt eine Partie für zwei Geräte an und liefert Partie, Tokens und den Sitz am Zug.</summary>
    private async Task<(Guid GameId, string[] Tokens, int Current)> CreateAsync(HubConnection c)
    {
        var created = await c.InvokeAsync<JsonElement>("CreateGame", new { seats = TwoHumans, seed = 11UL });
        var gameId = created.GetProperty("gameId").GetGuid();
        string[] tokens = [.. created.GetProperty("tokens").EnumerateArray().Select(t => t.GetString()!)];
        await using var probe = await _factory.ConnectAsync();
        var view = (await Hub.AttachAsync(probe, gameId, tokens)).GetProperty("view");
        return (gameId, tokens, view.GetProperty("currentPlayer").GetInt32());
    }

    [Fact]
    public async Task TheAiPlaysTheTurnOfAnAbsentHumanWhileTheOtherWaits()
    {
        await using var setup = await _factory.ConnectAsync();
        var (gameId, tokens, current) = await CreateAsync(setup);
        var other = 1 - current;

        await using var waiting = await _factory.ConnectAsync();
        var substituted = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        var moved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        waiting.On<JsonElement>(GameHub.SeatSubstituted, m => substituted.TrySetResult(m));
        waiting.On<JsonElement>(GameHub.StateChanged, m =>
        {
            if (m.GetProperty("view").GetProperty("currentPlayer").GetInt32() == other)
            {
                moved.TrySetResult();
            }
        });
        Assert.True((await Hub.AttachAsync(waiting, gameId, tokens[other])).GetProperty("ok").GetBoolean());

        var message = await substituted.Task.WaitAsync(TimeSpan.FromSeconds(15));
        Assert.Equal(current, message.GetProperty("seat").GetInt32());
        Assert.Equal(gameId, message.GetProperty("gameId").GetGuid());
        await moved.Task.WaitAsync(TimeSpan.FromSeconds(15)); // die KI hat für den Abwesenden gesetzt, jetzt ist der andere dran
    }

    [Fact]
    public async Task NothingIsTakenOverWhenNobodyWaitsOrThePlayerIsPresent()
    {
        await using var setup = await _factory.ConnectAsync();
        var (gameId, tokens, current) = await CreateAsync(setup);

        // Der Spieler am Zug ist verbunden: keine Übernahme
        await using var present = await _factory.ConnectAsync();
        var substituted = 0;
        present.On<JsonElement>(GameHub.SeatSubstituted, _ => Interlocked.Increment(ref substituted));
        await Hub.AttachAsync(present, gameId, tokens[current]);
        await Task.Delay(TimeSpan.FromSeconds(2.5));

        Assert.Equal(0, Volatile.Read(ref substituted));
        var view = await present.InvokeAsync<JsonElement>("GetSnapshot", gameId);
        Assert.Equal(0, view.GetProperty("version").GetInt64()); // niemand hat gezogen
    }
}
