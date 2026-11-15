using Conquer.Application.Games;
using Conquer.Engine;
using Conquer.Engine.Actions;
using Conquer.Engine.State;

namespace Conquer.Application.Tests;

/// <summary>ADR-0002 und MULTIPLAYER §1: Version, Idempotenz, Serialisierung, Autorisierung, Wiederaufnahme.</summary>
public class SessionTests
{
    [Fact]
    public async Task Submit_AcceptedActionIncrementsVersionAndPersists()
    {
        var (_, repo, _, session) = await TestGame.CreateAsync();
        var state = session.State;

        var result = await session.SubmitAsync(state.CurrentPlayer, Guid.NewGuid(), state.Version, TestGame.NextSimpleAction(state));

        Assert.True(result.Accepted);
        Assert.Equal(state.Version + 1, result.Version);
        Assert.Equal(result.Version, session.State.Version);
        Assert.NotEmpty(result.Events);
        Assert.Equal(1, repo.SaveCount);
    }

    [Fact]
    public async Task Submit_StaleVersionIsRejected()
    {
        var (_, repo, _, session) = await TestGame.CreateAsync();
        var state = session.State;

        var result = await session.SubmitAsync(state.CurrentPlayer, Guid.NewGuid(), state.Version + 5, TestGame.NextSimpleAction(state));

        Assert.False(result.Accepted);
        Assert.Equal(SessionErrors.StaleVersion, result.ErrorCode);
        Assert.Equal(state.Version, result.Version);
        Assert.Equal(0, repo.SaveCount);
    }

    [Fact]
    public async Task Submit_SameActionIdIsAppliedExactlyOnce()
    {
        var (_, repo, _, session) = await TestGame.CreateAsync();
        var state = session.State;
        var id = Guid.NewGuid();
        var action = TestGame.NextSimpleAction(state);

        var first = await session.SubmitAsync(state.CurrentPlayer, id, state.Version, action);
        var again = await session.SubmitAsync(state.CurrentPlayer, id, state.Version, action);

        Assert.Equal(first with { Replayed = true }, again); // gespeichertes Ergebnis, als Wiederholung markiert
        Assert.Equal(1, repo.SaveCount);
        Assert.Equal(state.Version + 1, session.State.Version);
    }

    [Fact]
    public async Task Submit_EngineRejectionReturnsEngineCode()
    {
        var (_, _, _, session) = await TestGame.CreateAsync();
        var state = session.State;
        var other = state.TurnOrder.First(p => p != state.CurrentPlayer);

        var result = await session.SubmitAsync(other, Guid.NewGuid(), state.Version, new EndTurn());

        Assert.False(result.Accepted);
        Assert.Equal(ActionErrors.NotYourTurn, result.ErrorCode);
    }

    [Fact]
    public async Task Submit_UnknownSeatIsRejected()
    {
        var (_, _, _, session) = await TestGame.CreateAsync();

        var result = await session.SubmitAsync(7, Guid.NewGuid(), session.State.Version, new EndTurn());

        Assert.Equal(SessionErrors.UnknownSeat, result.ErrorCode);
    }

    [Fact]
    public async Task Submit_ConcurrentSubmissionsAreSerialized()
    {
        var (_, repo, _, session) = await TestGame.CreateAsync();
        var state = session.State;
        var action = TestGame.NextSimpleAction(state);

        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ =>
            Task.Run(() => session.SubmitAsync(state.CurrentPlayer, Guid.NewGuid(), state.Version, action))));

        Assert.Single(results, r => r.Accepted);
        Assert.Equal(19, results.Count(r => r.ErrorCode == SessionErrors.StaleVersion));
        Assert.Equal(1, repo.SaveCount);
    }

    [Fact]
    public async Task Submit_RejectionsAreNotRememberedSoRetryWithSameIdWorks()
    {
        var (_, _, _, session) = await TestGame.CreateAsync();
        var state = session.State;
        var id = Guid.NewGuid();
        var action = TestGame.NextSimpleAction(state);

        var stale = await session.SubmitAsync(state.CurrentPlayer, id, state.Version + 1, action);
        var retry = await session.SubmitAsync(state.CurrentPlayer, id, state.Version, action);

        Assert.Equal(SessionErrors.StaleVersion, stale.ErrorCode);
        Assert.True(retry.Accepted);
    }

    [Fact]
    public async Task Submit_ReusedActionIdForOtherSeatOrActionIsRejectedWithoutLeakingEvents()
    {
        var (_, _, _, session) = await TestGame.CreateAsync();
        var state = session.State;
        var id = Guid.NewGuid();
        var action = TestGame.NextSimpleAction(state);
        Assert.True((await session.SubmitAsync(state.CurrentPlayer, id, state.Version, action)).Accepted);
        var other = state.TurnOrder.First(p => p != state.CurrentPlayer);

        var otherSeat = await session.SubmitAsync(other, id, state.Version, action);
        var otherAction = await session.SubmitAsync(state.CurrentPlayer, id, state.Version, new EndTurn());

        Assert.Equal(SessionErrors.ActionIdReused, otherSeat.ErrorCode);
        Assert.Empty(otherSeat.Events);
        Assert.Equal(SessionErrors.ActionIdReused, otherAction.ErrorCode);
    }

    [Fact]
    public async Task Submit_IdempotencyKeysAreBounded()
    {
        var (_, repo, _, session) = await TestGame.CreateAsync();
        var first = Guid.NewGuid();
        var s0 = session.State;
        var firstAction = TestGame.NextSimpleAction(s0);
        Assert.True((await session.SubmitAsync(s0.CurrentPlayer, first, s0.Version, firstAction)).Accepted);
        for (var i = 0; i < GameSession.ProcessedActionCapacity; i++)
        {
            var s = session.State;
            Assert.True((await session.SubmitAsync(s.CurrentPlayer, Guid.NewGuid(), s.Version, TestGame.NextSimpleAction(s))).Accepted);
        }

        // Der älteste Schlüssel ist verdrängt: dieselbe actionId wird wie neu geprüft (hier: veraltete Version).
        var reused = await session.SubmitAsync(s0.CurrentPlayer, first, s0.Version, firstAction);

        Assert.Equal(SessionErrors.StaleVersion, reused.ErrorCode);
        Assert.Equal(GameSession.ProcessedActionCapacity + 1, repo.SaveCount);
    }

    [Fact]
    public async Task Submit_PersistenceFailureKeepsStateFaultsSessionAndServiceReloads()
    {
        var inner = new InMemoryGameRepository();
        var failing = new FailingRepository(inner);
        var service = new GameService(TestGame.Map, failing);
        var created = (await service.CreateGameAsync(TestGame.Seats(3), seed: 5)).Value;
        var session = (await service.GetAsync(created.GameId))!;
        var state = session.State;
        failing.FailNextSave = true;

        await Assert.ThrowsAsync<IOException>(() => session.SubmitAsync(state.CurrentPlayer, Guid.NewGuid(), state.Version, TestGame.NextSimpleAction(state)));

        Assert.Equal(state.Version, session.State.Version);
        Assert.True(session.Faulted);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => session.SubmitAsync(state.CurrentPlayer, Guid.NewGuid(), state.Version, TestGame.NextSimpleAction(state)));

        var reloaded = (await service.GetAsync(created.GameId))!;
        Assert.NotSame(session, reloaded);
        Assert.False(reloaded.Faulted);
        Assert.True((await reloaded.SubmitAsync(state.CurrentPlayer, Guid.NewGuid(), state.Version, TestGame.NextSimpleAction(state))).Accepted);
    }

    [Fact]
    public async Task Submit_CallbackRunsInsideLockWithResultingState()
    {
        var (_, _, _, session) = await TestGame.CreateAsync();
        var state = session.State;
        var calls = new List<(long ResultVersion, long StateVersion)>();

        var result = await session.SubmitAsync(state.CurrentPlayer, Guid.NewGuid(), state.Version, TestGame.NextSimpleAction(state),
            (r, s) =>
            {
                calls.Add((r.Version, s.Version));
                return Task.CompletedTask;
            });

        Assert.Equal([(result.Version, result.Version)], calls);
        Assert.False(result.Replayed);
    }

    [Fact]
    public async Task Submit_CallbackHoldsTheLockUntilItCompletes()
    {
        // Regressionstest (Nachprüfung #18): solange der Callback läuft, wird keine weitere Aktion verarbeitet.
        var (_, _, _, session) = await TestGame.CreateAsync();
        var s0 = session.State;
        var release = new TaskCompletionSource();
        var entered = new TaskCompletionSource();

        var first = session.SubmitAsync(s0.CurrentPlayer, Guid.NewGuid(), s0.Version, TestGame.NextSimpleAction(s0), async (_, _) =>
        {
            entered.SetResult();
            await release.Task;
        });
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var s1 = session.State;
        var second = session.SubmitAsync(s1.CurrentPlayer, Guid.NewGuid(), s1.Version, TestGame.NextSimpleAction(s1));
        await Task.Delay(100);

        Assert.False(second.IsCompleted);
        release.SetResult();
        Assert.True((await first).Accepted);
        Assert.True((await second.WaitAsync(TimeSpan.FromSeconds(10))).Accepted);
    }

    [Fact]
    public async Task Submit_ReplayIsFlaggedAndDoesNotInvokeCallback()
    {
        var (_, _, _, session) = await TestGame.CreateAsync();
        var state = session.State;
        var id = Guid.NewGuid();
        var action = TestGame.NextSimpleAction(state);
        var calls = 0;
        AcceptedCallback callback = (_, _) =>
        {
            calls++;
            return Task.CompletedTask;
        };

        await session.SubmitAsync(state.CurrentPlayer, id, state.Version, action, callback);
        var replay = await session.SubmitAsync(state.CurrentPlayer, id, state.Version, action, callback);

        Assert.True(replay.Accepted);
        Assert.True(replay.Replayed);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task Submit_ConcurrentCallbacksObserveStrictVersionOrder()
    {
        var (_, _, _, session) = await TestGame.CreateAsync();
        var observed = new System.Collections.Concurrent.ConcurrentQueue<long>();

        // 30 Aktionen nacheinander, aber jede Einreichung startet parallel mehrere Versuche mit derselben Version.
        for (var i = 0; i < 30; i++)
        {
            var s = session.State;
            var action = TestGame.NextSimpleAction(s);
            await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => session.SubmitAsync(s.CurrentPlayer, Guid.NewGuid(), s.Version, action,
                async (r, st) =>
                {
                    await Task.Yield();
                    observed.Enqueue(st.Version);
                }))));
        }

        Assert.Equal(Enumerable.Range(1, 30).Select(v => (long)v), observed);
    }

    [Fact]
    public async Task Submit_CancellationAfterLockDoesNotAbortSaving()
    {
        var (_, repo, _, session) = await TestGame.CreateAsync();
        var state = session.State;
        using var cts = new CancellationTokenSource();

        var result = await session.SubmitAsync(state.CurrentPlayer, Guid.NewGuid(), state.Version, TestGame.NextSimpleAction(state), cancellationToken: cts.Token);
        await cts.CancelAsync();

        Assert.True(result.Accepted);
        Assert.Equal(1, repo.SaveCount);
    }

    private sealed class FailingRepository(IGameRepository inner) : IGameRepository
    {
        public bool FailNextSave { get; set; }

        public Task CreateAsync(Guid gameId, GameState state, System.Collections.Immutable.ImmutableArray<SeatInfo> seats, CancellationToken cancellationToken) =>
            inner.CreateAsync(gameId, state, seats, cancellationToken);

        public Task SaveAsync(Guid gameId, GameState state, IReadOnlyList<Engine.Events.GameEvent> events, Guid actionId, CancellationToken cancellationToken)
        {
            if (FailNextSave)
            {
                FailNextSave = false;
                throw new IOException("Datenbank nicht erreichbar");
            }

            return inner.SaveAsync(gameId, state, events, actionId, cancellationToken);
        }

        public Task<(GameState State, System.Collections.Immutable.ImmutableArray<SeatInfo> Seats)?> LoadAsync(Guid gameId, CancellationToken cancellationToken) =>
            inner.LoadAsync(gameId, cancellationToken);

        public Task<IReadOnlyList<Guid>> DeleteFinishedBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken) =>
            inner.DeleteFinishedBeforeAsync(cutoff, cancellationToken);
    }

    [Fact]
    public async Task Service_NeedsAHumanAndIssuesNoTokensForAiSeats()
    {
        // E-20 und Review #33: reine KI-Partien gibt es nicht; KI-Sitze bekommen kein Token
        var service = new GameService(TestGame.Map, new InMemoryGameRepository());

        var aiOnly = await service.CreateGameAsync([new SeatRequest("A", SeatKind.Ai, 1), new SeatRequest("B", SeatKind.Ai, 2)]);
        var mixed = await service.CreateGameAsync([new SeatRequest("A", SeatKind.Human, 1), new SeatRequest("B", SeatKind.Ai, 2)]);

        Assert.Equal("game.noHuman", aiOnly.Error!.Code);
        Assert.NotEmpty(mixed.Value.Tokens[0]);
        Assert.Empty(mixed.Value.Tokens[1]);
        var session = (await service.GetAsync(mixed.Value.GameId))!;
        Assert.Equal([0], GameService.AuthorizedSeats(session, mixed.Value.Tokens).ToArray());
    }

    [Fact]
    public async Task Service_RejectsClientActionsForAiSeatsEvenWithAToken()
    {
        // Zusätzliche Sperre (E-17): z. B. Partien aus der Zeit vor Review #33, in denen KI-Sitze noch Tokens hatten
        var state = Engine.Setup.GameSetup.Create(TestGame.Map, [new Engine.Setup.SeatDefinition(SeatKind.Ai, 1), new Engine.Setup.SeatDefinition(SeatKind.Human, 2)], Engine.Rules.RuleSet.Classic, 7).Value.State;
        var token = GameService.NewToken();
        var seats = System.Collections.Immutable.ImmutableArray.Create(
            new SeatInfo(0, "KI", SeatKind.Ai, 1, GameService.HashToken(token)),
            new SeatInfo(1, "Ben", SeatKind.Human, 2, GameService.HashToken(GameService.NewToken())));
        var repository = new InMemoryGameRepository();
        using var session = new GameSession(Guid.NewGuid(), TestGame.Map, state, seats, repository);
        await repository.CreateAsync(session.Id, state, seats, CancellationToken.None);

        var result = await GameService.SubmitAsync(session, [token], 0, Guid.NewGuid(), state.Version, TestGame.NextSimpleAction(state));

        Assert.Equal(SessionErrors.AiSeat, result.ErrorCode);
    }

    [Fact]
    public async Task Service_RejectsInvalidNamesAndPassesEngineErrors()
    {
        var service = new GameService(TestGame.Map, new InMemoryGameRepository());

        var emptyName = await service.CreateGameAsync([new SeatRequest(" ", SeatKind.Human, 1), new SeatRequest("B", SeatKind.Human, 2)]);
        var longName = await service.CreateGameAsync([new SeatRequest(new string('x', 16), SeatKind.Human, 1), new SeatRequest("B", SeatKind.Human, 2)]);
        var onePlayer = await service.CreateGameAsync([new SeatRequest("A", SeatKind.Human, 1)]);

        Assert.Equal("game.invalidName", emptyName.Error!.Code);
        Assert.Equal("game.invalidName", longName.Error!.Code);
        Assert.Equal(Engine.Setup.SetupErrors.PlayerCount, onePlayer.Error!.Code);
    }

    [Fact]
    public async Task Service_TokensAreUniqueHashedAndAuthorizeOnlyTheirSeat()
    {
        var (_, _, game, session) = await TestGame.CreateAsync();

        Assert.Equal(3, game.Tokens.Distinct().Count());
        Assert.All(game.Tokens, t => Assert.True(t.Length >= 43)); // 256 Bit Base64url
        Assert.All(session.Seats, s => Assert.DoesNotContain(game.Tokens, t => s.TokenHash.Contains(t, StringComparison.Ordinal)));
        Assert.Equal([1], GameService.AuthorizedSeats(session, [game.Tokens[1]]).ToArray());
        Assert.Equal([0, 2], GameService.AuthorizedSeats(session, [game.Tokens[0], game.Tokens[2], "falsch"]).ToArray());
        Assert.Empty(GameService.AuthorizedSeats(session, ["falsch", ""]));
    }

    [Fact]
    public async Task Service_SubmitRequiresTokenOfSeat()
    {
        var (_, _, game, session) = await TestGame.CreateAsync();
        var state = session.State;
        var p = state.CurrentPlayer;
        var wrong = game.Tokens[(p + 1) % 3];

        var denied = await GameService.SubmitAsync(session, [wrong], p, Guid.NewGuid(), state.Version, TestGame.NextSimpleAction(state));
        var allowed = await GameService.SubmitAsync(session, [game.Tokens[p]], p, Guid.NewGuid(), state.Version, TestGame.NextSimpleAction(state));

        Assert.Equal(SessionErrors.NotAuthorized, denied.ErrorCode);
        Assert.True(allowed.Accepted);
    }

    [Fact]
    public async Task Service_RestoresGameFromRepositoryAfterRestart()
    {
        var (_, repo, game, session) = await TestGame.CreateAsync();
        for (var i = 0; i < 10; i++)
        {
            var s = session.State;
            Assert.True((await session.SubmitAsync(s.CurrentPlayer, Guid.NewGuid(), s.Version, TestGame.NextSimpleAction(s))).Accepted);
        }

        var restarted = new GameService(TestGame.Map, repo);
        var restored = await restarted.GetAsync(game.GameId);

        Assert.NotNull(restored);
        Assert.Equal(session.State.ToCanonicalString(), restored.State.ToCanonicalString());
        Assert.Equal(session.Seats.ToArray(), restored.Seats.ToArray());
        Assert.Null(await restarted.GetAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task Service_CreatedGamesWithoutSeedDiffer()
    {
        var service = new GameService(TestGame.Map, new InMemoryGameRepository());
        var a = (await service.CreateGameAsync(TestGame.Seats(3))).Value;
        var b = (await service.CreateGameAsync(TestGame.Seats(3))).Value;

        var sa = (await service.GetAsync(a.GameId))!.State;
        var sb = (await service.GetAsync(b.GameId))!.State;

        Assert.NotEqual(sa.Random, sb.Random);
        Assert.NotEqual(a.GameId, b.GameId);
    }
}
