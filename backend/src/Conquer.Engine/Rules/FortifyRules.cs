using System.Collections.Immutable;
using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.Randomness;
using Conquer.Engine.State;

namespace Conquer.Engine.Rules;

/// <summary>
/// Bewegungsregel (E-3, ARCHITECTURE §2.1): ob Einheiten von einem eigenen Land in ein anderes dürfen.
/// Vertrag: liefert <c>false</c> (keine Exception), wenn ein Land unbekannt ist, Quelle oder Ziel nicht dem Spieler
/// gehören oder Quelle und Ziel gleich sind; damit auch für KI und UI-Hinweise direkt nutzbar.
/// Die Anzahl der Einheiten (GR-B-02) prüft die Regel nicht.
/// </summary>
public interface IFortifyRule
{
    bool CanMove(MapDefinition map, GameState state, int playerId, string source, string destination);
}

/// <summary>
/// Standard <c>ConnectedOnce</c> (GR-B-01): Quelle und Ziel sind über eine durchgehende Kette eigener, benachbarter
/// Länder verbunden (Breitensuche, ordinal deterministisch).
/// </summary>
public sealed class ConnectedFortifyRule : IFortifyRule
{
    public static ConnectedFortifyRule Instance { get; } = new();

    public bool CanMove(MapDefinition map, GameState state, int playerId, string source, string destination)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(state);
        if (source is null || destination is null || string.Equals(source, destination, StringComparison.Ordinal) ||
            !state.Territories.TryGetValue(source, out var from) || !state.Territories.TryGetValue(destination, out var to) ||
            from.Owner != playerId || to.Owner != playerId)
        {
            return false;
        }

        var visited = new HashSet<string>(StringComparer.Ordinal) { source };
        var queue = new Queue<string>([source]);
        while (queue.TryDequeue(out var current))
        {
            foreach (var next in map.NeighborsOf(current))
            {
                if (state.Territories[next].Owner != playerId || !visited.Add(next))
                {
                    continue;
                }

                if (string.Equals(next, destination, StringComparison.Ordinal))
                {
                    return true;
                }

                queue.Enqueue(next);
            }
        }

        return false;
    }
}

/// <summary>
/// <c>AdjacentOnce</c> und <c>Unlimited</c> (GR-B-01, E-3): nur in ein angrenzendes eigenes Land.
/// </summary>
public sealed class AdjacentFortifyRule : IFortifyRule
{
    public static AdjacentFortifyRule Instance { get; } = new();

    public bool CanMove(MapDefinition map, GameState state, int playerId, string source, string destination)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(state);
        return source is not null && destination is not null && !string.Equals(source, destination, StringComparison.Ordinal) &&
            state.Territories.TryGetValue(source, out var from) && state.Territories.TryGetValue(destination, out var to) &&
            from.Owner == playerId && to.Owner == playerId && map.AreAdjacent(source, destination);
    }
}

/// <summary>
/// Bewegen und Zugende (GR-B-01 … GR-B-03): bei <c>ConnectedOnce</c>/<c>AdjacentOnce</c> höchstens eine freiwillige
/// Bewegung, mit ihr oder dem Verzicht endet der Zug; bei <c>Unlimited</c> beliebig viele Einzelschritte bis „Zug
/// beenden“. Im Quellland bleibt immer mindestens 1 Einheit. Interne Bausteine von <see cref="GameRules"/>.
/// </summary>
internal static class FortifyRules
{
    public static EngineResult<ActionOutcome> Fortify(MapDefinition map, GameState state, int playerId, Fortify action, IRandomSource random)
    {
        if (TurnRules.RequireTurnAndPhase(state, playerId, GamePhase.Fortify) is { } error)
        {
            return error;
        }

        if (action.From is null || !state.Territories.TryGetValue(action.From, out var source) ||
            action.To is null || !state.Territories.TryGetValue(action.To, out var target))
        {
            return GameRules.Fail(ActionErrors.UnknownTerritory, $"Unbekanntes Land '{action.From}' oder '{action.To}'.");
        }

        if (source.Owner != playerId || target.Owner != playerId)
        {
            return GameRules.Fail(ActionErrors.NotOwner, "Bewegt wird nur zwischen eigenen Ländern.");
        }

        if (string.Equals(action.From, action.To, StringComparison.Ordinal))
        {
            return GameRules.Fail(ActionErrors.SameTerritory, "Quelle und Ziel sind dasselbe Land.");
        }

        // GR-B-02
        if (action.Armies < 1 || action.Armies > source.Armies - 1)
        {
            return GameRules.Fail(ActionErrors.InvalidCount, $"Bewegt werden 1 bis {source.Armies - 1} Einheiten, angegeben: {action.Armies}.");
        }

        // GR-B-01
        if (!RuleFor(state.Rules.Fortify).CanMove(map, state, playerId, action.From, action.To))
        {
            return state.Rules.Fortify == FortifyRule.ConnectedOnce
                ? GameRules.Fail(ActionErrors.NotConnected, $"'{action.From}' und '{action.To}' sind nicht über eigene Länder verbunden.")
                : GameRules.Fail(ActionErrors.NotAdjacent, $"'{action.From}' und '{action.To}' sind nicht benachbart.");
        }

        var moved = state with
        {
            Territories = state.Territories
                .SetItem(action.From, source with { Armies = source.Armies - action.Armies })
                .SetItem(action.To, target with { Armies = target.Armies + action.Armies }),
        };

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.Add(new ArmiesMoved(playerId, action.From, action.To, action.Armies));

        // Unlimited (Legacy, E-3): weitere Schritte möglich, der Zug endet erst mit „Zug beenden“
        if (state.Rules.Fortify == FortifyRule.Unlimited)
        {
            return EngineResult<ActionOutcome>.Success(new ActionOutcome(moved with { FortifiedThisTurn = true }, events.ToImmutable()));
        }

        // GR-B-03
        var ended = TurnRules.EndTurn(map, moved, playerId, random);
        events.AddRange(ended.Events);
        return EngineResult<ActionOutcome>.Success(new ActionOutcome(ended.State, events.ToImmutable()));
    }

    /// <summary>GR-B-03: Verzicht auf die Bewegung beendet den Zug.</summary>
    public static EngineResult<ActionOutcome> EndTurn(MapDefinition map, GameState state, int playerId, IRandomSource random)
    {
        if (TurnRules.RequireTurnAndPhase(state, playerId, GamePhase.Fortify) is { } error)
        {
            return error;
        }

        var ended = TurnRules.EndTurn(map, state, playerId, random);
        return EngineResult<ActionOutcome>.Success(new ActionOutcome(ended.State, ended.Events));
    }

    /// <summary>Prüfregel zur Bewegungsoption (E-3); auch für KI und Hinweise nutzbar.</summary>
    public static IFortifyRule RuleFor(FortifyRule rule) => rule switch
    {
        FortifyRule.ConnectedOnce => ConnectedFortifyRule.Instance,
        FortifyRule.AdjacentOnce or FortifyRule.Unlimited => AdjacentFortifyRule.Instance,
        _ => throw new InvalidOperationException($"Bewegungsregel {rule} ist nicht implementiert."),
    };
}

/// <summary>Zugende und Zugwechsel (GR-B-03, GR-S-01, GR-A-07).</summary>
internal static class TurnRules
{
    /// <summary>Reihenfolge: Karte ziehen (GR-A-07) → <see cref="TurnEnded"/> → Zugbeginn des Nächsten.</summary>
    public static (GameState State, ImmutableArray<GameEvent> Events) EndTurn(MapDefinition map, GameState state, int playerId, IRandomSource random)
    {
        var drawn = CardRules.DrawAtTurnEnd(state, playerId, random);
        state = drawn.State;

        // GR-S-11: Ein beendeter Zug setzt die Zwangszugenden zurück (StallRules setzt sie danach wieder, wenn erzwungen).
        state = state with { Players = state.Players.SetItem(playerId, state.Players[playerId] with { StalledTurns = 0 }) };

        // GR-S-01/GR-S-12: Ausgeschiedene und Aufgebende werden übersprungen. Es gibt immer einen aktiven Nachfolger,
        // sonst wäre die Partie bereits beendet (GR-S-02, GR-S-13).
        var count = state.TurnOrder.Length;
        var nextIndex = Enumerable.Range(1, count)
            .Select(step => (state.TurnIndex + step) % count)
            .First(i => StallRules.IsActive(state.Players[state.TurnOrder[i]]));
        var started = PlacementRules.StartTurn(map, state, nextIndex, state.Turn + 1);
        return (started.State, [.. drawn.Events, new TurnEnded(playerId, state.Turn), .. started.Events]);
    }

    public static EngineResult<ActionOutcome>? RequireTurnAndPhase(GameState state, int playerId, GamePhase phase)
    {
        if (playerId != state.CurrentPlayer)
        {
            return GameRules.Fail(ActionErrors.NotYourTurn, $"Spieler {state.CurrentPlayer} ist an der Reihe, nicht {playerId}.");
        }

        return state.Phase != phase
            ? GameRules.Fail(ActionErrors.WrongPhase, $"Aktion nur in Phase {phase} erlaubt, aktuell {state.Phase}.")
            : null;
    }
}
