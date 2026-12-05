using System.Collections.Immutable;
using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.Randomness;
using Conquer.Engine.Rules;
using Conquer.Engine.State;

namespace Conquer.Engine;

/// <summary>Ergebnis einer angewendeten Aktion: Folgezustand (Version + 1) und Ereignisse.</summary>
public sealed record ActionOutcome(GameState State, ImmutableArray<GameEvent> Events);

/// <summary>Stabile Fehlercodes für Aktionen.</summary>
public static class ActionErrors
{
    public const string MapMismatch = "action.mapMismatch";
    public const string UnknownPlayer = "action.unknownPlayer";
    public const string UnknownAction = "action.unknownAction";
    public const string NotYourTurn = "action.notYourTurn";
    public const string WrongPhase = "action.wrongPhase";
    public const string UnknownTerritory = "action.unknownTerritory";
    public const string NotOwner = "action.notOwner";
    public const string InvalidCount = "action.invalidCount";
    public const string OwnTarget = "action.ownTarget";
    public const string NotAdjacent = "action.notAdjacent";
    public const string TooFewArmies = "action.tooFewArmies";
    public const string InvalidDice = "action.invalidDice";
    public const string SameTerritory = "action.sameTerritory";
    public const string NotConnected = "action.notConnected";
    public const string GameOver = "action.gameOver";
    public const string CardNotInHand = "action.cardNotInHand";
    public const string InvalidSet = "action.invalidSet";
    public const string InvalidBonusTerritory = "action.invalidBonusTerritory";
    public const string TradeRequired = "action.tradeRequired";
    public const string NotAiSeat = "action.notAiSeat";
    public const string NotDefender = "action.notDefender";
    public const string NoTurnTimer = "action.noTurnTimer";
    public const string NotHumanSeat = "action.notHumanSeat";
    public const string AwaitingDefense = "action.awaitingDefense";
    public const string AlreadyMoved = "action.alreadyMoved";
    public const string Paused = "action.paused";
    public const string NotPaused = "action.notPaused";
    public const string AlreadyPaused = "action.alreadyPaused";
    public const string PauseNotOver = "action.pauseNotOver";
    public const string NotVoter = "action.notVoter";
    public const string AlreadyVoted = "action.alreadyVoted";
}

/// <summary>
/// Regelkern (ADR-0001): <c>Apply(Karte, Zustand, Spieler, Aktion) → Folgezustand + Ereignisse</c> oder fachlicher Fehler.
/// Reine Funktion; ein abgelehnter Aufruf verändert nichts. Jede angenommene Aktion erhöht die Version um 1.
/// </summary>
public static class GameRules
{
    /// <summary>
    /// Wendet die Aktion an. Zufall entsteht aus <see cref="GameState.Random"/>; der Folgezustand des Generators wird
    /// im neuen Zustand gespeichert (Muster: Zustand → frische Quelle → Folgezustand).
    /// </summary>
    public static EngineResult<ActionOutcome> Apply(MapDefinition map, GameState state, int playerId, GameAction action)
    {
        ArgumentNullException.ThrowIfNull(state);
        var random = new SeededRandomSource(state.Random);
        var result = Apply(map, state, playerId, action, random);
        return result.IsSuccess
            ? EngineResult<ActionOutcome>.Success(result.Value with { State = result.Value.State with { Random = random.State } })
            : result;
    }

    /// <summary>
    /// Wie <see cref="Apply(MapDefinition, GameState, int, GameAction)"/>, aber mit eingespeister Quelle (Tests mit
    /// festgelegten Würfeln). Der Zufallszustand im Ergebnis bleibt der der Eingabe.
    /// </summary>
    internal static EngineResult<ActionOutcome> Apply(MapDefinition map, GameState state, int playerId, GameAction action, IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(action);

        if (!string.Equals(map.Id, state.MapId, StringComparison.Ordinal))
        {
            return Fail(ActionErrors.MapMismatch, $"Karte '{map.Id}' passt nicht zur Partie ('{state.MapId}').");
        }

        if (playerId < 0 || playerId >= state.Players.Length)
        {
            return Fail(ActionErrors.UnknownPlayer, $"Unbekannter Spieler {playerId}.");
        }

        if (state.Phase == GamePhase.GameOver)
        {
            return Fail(ActionErrors.GameOver, $"Die Partie ist beendet; Sieger ist Spieler {state.Winner}.");
        }

        // GR-P-02: Während der Pause ist nur die Stimme fürs Weiterspielen erlaubt (ADR-0008)
        if (state.Pause is not null && action is not VoteResume)
        {
            return Fail(ActionErrors.Paused, "Die Partie ist pausiert.");
        }

        if (action is VoteResume)
        {
            var vote = PauseRules.Vote(state, playerId);
            return vote.IsSuccess
                ? EngineResult<ActionOutcome>.Success(vote.Value with { State = vote.Value.State with { Version = state.Version + 1 } })
                : vote;
        }

        var result = action switch
        {
            PlaceArmies place => PlacementRules.Place(map, state, playerId, place),
            Attack attack => AttackRules.Attack(map, state, playerId, attack, random),
            ChooseDefense defense => AttackRules.ChooseDefense(map, state, playerId, defense, random),
            Occupy occupy => AttackRules.Occupy(state, playerId, occupy),
            EndAttack => AttackRules.EndAttack(state, playerId),
            ResumeAttack => AttackRules.ResumeAttack(state, playerId),
            Fortify fortify => FortifyRules.Fortify(map, state, playerId, fortify, random),
            EndTurn => FortifyRules.EndTurn(map, state, playerId, random),
            TradeCards trade => CardRules.Trade(map, state, playerId, trade),
            _ => Fail(ActionErrors.UnknownAction, $"Unbekannte Aktion {action.GetType().Name}."),
        };

        if (!result.IsSuccess)
        {
            return result;
        }

        var outcome = result.Value;
        if (outcome.State.Rules.Victory == VictoryRule.Missions)
        {
            // Aktionen der Setzrunde zählen nicht für Missionen (GR-S-08), auch wenn danach Zug 1 beginnt. Die Wahl des
            // Verteidigers (GR-A-08) setzt den Angriff des aktiven Spielers fort; Handelnder ist der Angreifer.
            int? actor = state.Phase == GamePhase.InitialPlacement ? null : action is ChooseDefense ? state.CurrentPlayer : playerId;
            outcome = CheckMissions(map, outcome, actor);
        }

        return EngineResult<ActionOutcome>.Success(outcome with { State = outcome.State with { Version = state.Version + 1 } });
    }

    /// <summary>
    /// Wendet eine Systemaktion des Servers an (ADR-0007): betrifft immer den aktiven Sitz, sonst wie
    /// <see cref="Apply(MapDefinition, GameState, int, GameAction)"/> (Zufall, Missionsprüfung, Version + 1).
    /// </summary>
    public static EngineResult<ActionOutcome> ApplySystem(MapDefinition map, GameState state, SystemAction action)
    {
        ArgumentNullException.ThrowIfNull(state);
        var random = new SeededRandomSource(state.Random);
        var result = ApplySystem(map, state, action, random);
        return result.IsSuccess
            ? EngineResult<ActionOutcome>.Success(result.Value with { State = result.Value.State with { Random = random.State } })
            : result;
    }

    internal static EngineResult<ActionOutcome> ApplySystem(MapDefinition map, GameState state, SystemAction action, IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(action);

        if (!string.Equals(map.Id, state.MapId, StringComparison.Ordinal))
        {
            return Fail(ActionErrors.MapMismatch, $"Karte '{map.Id}' passt nicht zur Partie ('{state.MapId}').");
        }

        if (state.Phase == GamePhase.GameOver)
        {
            return Fail(ActionErrors.GameOver, $"Die Partie ist beendet; Sieger ist Spieler {state.Winner}.");
        }

        // ADR-0008: Pause und Weiter ändern nur den Pausenzustand (keine Missionsprüfung, kein Zufall)
        var pauseResult = action switch
        {
            PauseGame pause => PauseRules.Pause(state, pause),
            ResumeGame resume => PauseRules.Resume(state, resume),
            _ => null,
        };
        if (pauseResult is not null)
        {
            return pauseResult.IsSuccess
                ? EngineResult<ActionOutcome>.Success(pauseResult.Value with { State = pauseResult.Value.State with { Version = state.Version + 1 } })
                : pauseResult;
        }

        // GR-P-02: Zwangszugende und Zeitlimit der Verteidigung ruhen während der Pause
        if (state.Pause is not null)
        {
            return Fail(ActionErrors.Paused, "Die Partie ist pausiert.");
        }

        var result = action switch
        {
            ForceEndTurn => StallRules.ForceEndTurn(map, state, random),
            TurnTimeout => StallRules.TurnTimeout(map, state, random),
            ResolveDefense => AttackRules.ResolveDefense(map, state, random),
            _ => Fail(ActionErrors.UnknownAction, $"Unbekannte Systemaktion {action.GetType().Name}."),
        };

        if (!result.IsSuccess)
        {
            return result;
        }

        var outcome = result.Value;
        if (outcome.State.Rules.Victory == VictoryRule.Missions)
        {
            // GR-S-08/E-31: Das automatische Setzen zählt wie eine Aktion des Sitzes (nicht in der Setzrunde).
            outcome = CheckMissions(map, outcome, state.Phase == GamePhase.InitialPlacement ? null : state.CurrentPlayer);
        }

        return EngineResult<ActionOutcome>.Success(outcome with { State = outcome.State with { Version = state.Version + 1 } });
    }

    /// <summary>
    /// GR-S-08: Nach jeder angenommenen Aktion Missionen prüfen (Handelnder, dann aktiver Spieler bei Zugbeginn);
    /// GR-S-10: bei Spielende alle Missionen aufdecken, auch wenn die Eroberung selbst die Partie beendet hat.
    /// </summary>
    private static ActionOutcome CheckMissions(MapDefinition map, ActionOutcome outcome, int? actor)
    {
        var state = outcome.State;
        if (state.Phase == GamePhase.GameOver)
        {
            return outcome.Events.OfType<MissionsRevealed>().Any()
                ? outcome
                : outcome with { Events = outcome.Events.Add(new MissionsRevealed(state.Missions)) };
        }

        if (MissionRules.WinnerAfterAction(map, state, actor) is { } winner)
        {
            var ended = MissionRules.End(state, winner);
            return new ActionOutcome(ended.State, outcome.Events.AddRange(ended.Events));
        }

        return outcome;
    }

    internal static EngineResult<ActionOutcome> Fail(string code, string message) =>
        EngineResult<ActionOutcome>.Failure(code, message);
}
