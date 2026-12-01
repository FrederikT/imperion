using System.Collections.Immutable;
using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.State;

namespace Conquer.Engine.Rules;

/// <summary>Pause in Online-Partien (GR-P-01 … GR-P-05, E-32, ADR-0008). Zeit kommt vom Server, die Engine vergleicht nur.</summary>
internal static class PauseRules
{
    /// <summary>GR-P-01/GR-P-03: Menschen, die beantragen und abstimmen (nicht ausgeschieden, nicht aufgegeben).</summary>
    public static bool IsVoter(GameState state, int playerId) =>
        playerId >= 0 && playerId < state.Players.Length
        && state.Players[playerId] is { Kind: SeatKind.Human } p && StallRules.IsActive(p);

    public static EngineResult<ActionOutcome> Pause(GameState state, PauseGame action)
    {
        if (state.Pause is not null)
        {
            return GameRules.Fail(ActionErrors.AlreadyPaused, "Die Partie ist bereits pausiert.");
        }

        if (!IsVoter(state, action.RequestedBy))
        {
            return GameRules.Fail(ActionErrors.NotVoter, $"Sitz {action.RequestedBy} kann keine Pause beantragen.");
        }

        var paused = state with { Pause = new PauseState(action.Until, action.RequestedBy, []) };
        return Success(paused, [new GamePaused(action.RequestedBy, action.Until)]);
    }

    public static EngineResult<ActionOutcome> Vote(GameState state, int playerId)
    {
        if (state.Pause is not { } pause)
        {
            return GameRules.Fail(ActionErrors.NotPaused, "Die Partie ist nicht pausiert.");
        }

        if (!IsVoter(state, playerId))
        {
            return GameRules.Fail(ActionErrors.NotVoter, $"Sitz {playerId} stimmt nicht über die Pause ab.");
        }

        if (pause.ResumeVotes.Contains(playerId))
        {
            return GameRules.Fail(ActionErrors.AlreadyVoted, $"Sitz {playerId} hat schon für das Weiterspielen gestimmt.");
        }

        var votes = pause.ResumeVotes.Add(playerId).Sort();
        var voters = Enumerable.Range(0, state.Players.Length).Where(id => IsVoter(state, id));
        if (voters.All(votes.Contains))
        {
            // GR-P-03: alle aktiven Menschen wollen weiter
            return Success(state with { Pause = null }, [new ResumeVoted(playerId), new GameResumed()]);
        }

        return Success(state with { Pause = pause with { ResumeVotes = votes } }, [new ResumeVoted(playerId)]);
    }

    public static EngineResult<ActionOutcome> Resume(GameState state, ResumeGame action)
    {
        if (state.Pause is not { } pause)
        {
            return GameRules.Fail(ActionErrors.NotPaused, "Die Partie ist nicht pausiert.");
        }

        // GR-P-04: nach Ablauf darf jeder weiter; vorher nur über die Stimmen aller (GR-P-03)
        return action.Now < pause.Until
            ? GameRules.Fail(ActionErrors.PauseNotOver, $"Die Pause dauert bis {pause.Until:O}.")
            : Success(state with { Pause = null }, [new GameResumed()]);
    }

    private static EngineResult<ActionOutcome> Success(GameState state, ImmutableArray<GameEvent> events) =>
        EngineResult<ActionOutcome>.Success(new ActionOutcome(state, events));
}
