using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>GR-P-01 … GR-P-05 (E-32, ADR-0008): Pause als Zustand der Engine.</summary>
public sealed class PauseTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Until = Start.AddMinutes(30);

    // Seats(3): 0 Mensch, 1 KI, 2 Mensch
    private static ActionOutcome Ok(EngineResult<ActionOutcome> result)
    {
        Assert.True(result.IsSuccess, result.Error?.Code + ": " + result.Error?.Message);
        return result.Value;
    }

    private static GameState Paused(GameState state) => Ok(GameRules.ApplySystem(Map, state, new PauseGame(Until, 0))).State;

    [Fact]
    public void GR_P01_PauseKeepsPhaseAndRandomAndIsVersioned()
    {
        var state = InAttackPhase(3);

        var outcome = Ok(GameRules.ApplySystem(Map, state, new PauseGame(Until, 0)));

        Assert.Equal(new PauseState(Until, 0, []).Until, outcome.State.Pause!.Until);
        Assert.Equal(state.Phase, outcome.State.Phase);
        Assert.Equal(state.Random, outcome.State.Random);
        Assert.Equal(state.Version + 1, outcome.State.Version);
        Assert.Contains(outcome.Events, e => e is GamePaused { RequestedBy: 0 });
        Assert.Contains($"pause={Until.UtcTicks},0,", outcome.State.ToCanonicalString());
        Assert.DoesNotContain("pause=", state.ToCanonicalString());
    }

    [Fact]
    public void GR_P01_OnlyActiveHumansRequestAndNotTwice()
    {
        var state = InAttackPhase(3);

        Assert.Equal(ActionErrors.NotVoter, GameRules.ApplySystem(Map, state, new PauseGame(Until, 1)).Error?.Code); // KI
        Assert.Equal(ActionErrors.AlreadyPaused, GameRules.ApplySystem(Map, Paused(state), new PauseGame(Until, 2)).Error?.Code);
        var over = state with { Phase = GamePhase.GameOver, Winner = 0 };
        Assert.Equal(ActionErrors.GameOver, GameRules.ApplySystem(Map, over, new PauseGame(Until, 0)).Error?.Code);
    }

    [Fact]
    public void GR_P02_NothingButTheVoteIsPossibleWhilePaused()
    {
        var state = Paused(InAttackPhase(3));
        var p = state.CurrentPlayer;

        Assert.Equal(ActionErrors.Paused, GameRules.Apply(Map, state, p, new EndAttack()).Error?.Code);
        Assert.Equal(ActionErrors.Paused, GameRules.ApplySystem(Map, state, new ResolveDefense()).Error?.Code);
        Assert.Equal(ActionErrors.Paused, GameRules.ApplySystem(Map, state, new ForceEndTurn()).Error?.Code);
    }

    [Fact]
    public void GR_P03_AllActiveHumansMustVoteToResumeEarly()
    {
        var state = Paused(InAttackPhase(3));

        var first = Ok(GameRules.Apply(Map, state, 0, new VoteResume()));
        Assert.NotNull(first.State.Pause);
        Assert.Equal([0], first.State.Pause!.ResumeVotes.ToArray());
        Assert.Equal(ActionErrors.AlreadyVoted, GameRules.Apply(Map, first.State, 0, new VoteResume()).Error?.Code);
        Assert.Equal(ActionErrors.NotVoter, GameRules.Apply(Map, first.State, 1, new VoteResume()).Error?.Code); // KI

        var second = Ok(GameRules.Apply(Map, first.State, 2, new VoteResume()));

        Assert.Null(second.State.Pause);
        Assert.Contains(second.Events, e => e is GameResumed);
        Assert.Equal(state.Version + 2, second.State.Version);
    }

    [Fact]
    public void GR_P03_EliminatedAndResignedHumansDoNotCount()
    {
        var state = InAttackPhase(3);
        state = state with { Players = state.Players.SetItem(2, state.Players[2] with { Eliminated = true }) };
        state = Paused(state);

        Assert.Equal(ActionErrors.NotVoter, GameRules.Apply(Map, state, 2, new VoteResume()).Error?.Code);
        var resumed = Ok(GameRules.Apply(Map, state, 0, new VoteResume())).State;

        Assert.Null(resumed.Pause);
    }

    [Fact]
    public void GR_P04_ResumeOnlyAfterTheTimeIsUp()
    {
        var state = Paused(InAttackPhase(3));

        Assert.Equal(ActionErrors.PauseNotOver, GameRules.ApplySystem(Map, state, new ResumeGame(Until.AddSeconds(-1))).Error?.Code);
        var resumed = Ok(GameRules.ApplySystem(Map, state, new ResumeGame(Until)));

        Assert.Null(resumed.State.Pause);
        Assert.Contains(resumed.Events, e => e is GameResumed);
        Assert.Equal(ActionErrors.NotPaused, GameRules.ApplySystem(Map, resumed.State, new ResumeGame(Until)).Error?.Code);
        Assert.Equal(ActionErrors.NotPaused, GameRules.Apply(Map, resumed.State, 0, new VoteResume()).Error?.Code);
    }

    [Fact]
    public void GR_P02_APendingDefenceSurvivesThePause()
    {
        var state = InAttackPhase(3);
        state = state with
        {
            Phase = GamePhase.AwaitDefense,
            PendingAttack = new PendingAttack("alaska", "kamchatka", 3, 2),
        };

        var resumed = Ok(GameRules.ApplySystem(Map, Paused(state), new ResumeGame(Until))).State;

        Assert.Equal((GamePhase.AwaitDefense, state.PendingAttack), (resumed.Phase, resumed.PendingAttack));
    }
}
