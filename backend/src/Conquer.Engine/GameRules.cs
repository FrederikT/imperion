using System.Collections.Immutable;
using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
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
}

/// <summary>
/// Regelkern (ADR-0001): <c>Apply(Karte, Zustand, Spieler, Aktion) → Folgezustand + Ereignisse</c> oder fachlicher Fehler.
/// Reine Funktion; ein abgelehnter Aufruf verändert nichts. Jede angenommene Aktion erhöht die Version um 1.
/// </summary>
public static class GameRules
{
    public static EngineResult<ActionOutcome> Apply(MapDefinition map, GameState state, int playerId, GameAction action)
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

        var result = action switch
        {
            PlaceArmies place => PlacementRules.Place(map, state, playerId, place),
            _ => Fail(ActionErrors.UnknownAction, $"Unbekannte Aktion {action.GetType().Name}."),
        };

        return result.IsSuccess
            ? EngineResult<ActionOutcome>.Success(result.Value with { State = result.Value.State with { Version = state.Version + 1 } })
            : result;
    }

    internal static EngineResult<ActionOutcome> Fail(string code, string message) =>
        EngineResult<ActionOutcome>.Failure(code, message);
}
