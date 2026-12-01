using System.Collections.Immutable;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.Randomness;
using Conquer.Engine.State;

namespace Conquer.Engine.Rules;

/// <summary>Zwangszugende und Aufgabe eines hängenden KI-Sitzes (GR-S-11 … GR-S-13, E-25, E-30, E-31, ADR-0007).</summary>
internal static class StallRules
{
    /// <summary>Ab so vielen Zwangszugenden in Folge gibt der Sitz auf („mehr als 3 Runden“, E-25).</summary>
    public const int ResignAfter = 4;

    public static EngineResult<ActionOutcome> ForceEndTurn(MapDefinition map, GameState state, IRandomSource random)
    {
        var playerId = state.CurrentPlayer;
        if (state.Players[playerId].Kind != SeatKind.Ai)
        {
            return GameRules.Fail(ActionErrors.NotAiSeat, $"Zwangszugende nur für KI-Sitze; Spieler {playerId} ist {state.Players[playerId].Kind}.");
        }

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        state = Settle(state, playerId, events);

        var stalled = state.Players[playerId].StalledTurns + 1;
        var resigned = stalled >= ResignAfter;
        events.Add(new TurnForceEnded(playerId, state.Turn, stalled));
        if (resigned)
        {
            // GR-S-12: Restliches Startkontingent der Setzrunde ebenfalls automatisch setzen (E-31), dann aufgeben.
            state = PlaceRoundRobin(state, playerId, state.Players[playerId].ArmiesToPlace, events);
            state = state with { Players = state.Players.SetItem(playerId, state.Players[playerId] with { Resigned = true }) };
            events.Add(new PlayerResigned(playerId));

            // GR-S-13: Bleibt nur ein aktiver Sitz, gewinnt er sofort.
            var active = state.TurnOrder.Where(id => IsActive(state.Players[id])).ToList();
            if (active.Count == 1)
            {
                events.Add(new PhaseChanged(playerId, state.Phase, GamePhase.GameOver));
                events.Add(new GameWon(active[0], state.Turn));
                return Success(End(state, active[0]), events);
            }
        }

        // Zugwechsel; der setzt den Zähler des Sitzes zurück, daher danach setzen.
        var next = Advance(map, state, playerId, random, events);
        next = next with { Players = next.Players.SetItem(playerId, next.Players[playerId] with { StalledTurns = stalled }) };
        return Success(next, events);
    }

    /// <summary>
    /// GR-S-14 (F-60, E-33): Zeit des Zugs abgelaufen. Wie ein Zwangszugende (Offenes erledigen, Zugwechsel), aber für
    /// Menschen und ohne Zähler oder Aufgabe. Während einer offenen Verteidigerwahl wird nicht beendet (der Angriff läuft).
    /// </summary>
    public static EngineResult<ActionOutcome> TurnTimeout(MapDefinition map, GameState state, IRandomSource random)
    {
        var playerId = state.CurrentPlayer;
        if (state.Rules.TurnTimeLimitMinutes <= 0)
        {
            return GameRules.Fail(ActionErrors.NoTurnTimer, "In dieser Partie gibt es kein Zeitlimit je Zug.");
        }

        if (state.Players[playerId].Kind != SeatKind.Human)
        {
            return GameRules.Fail(ActionErrors.NotHumanSeat, $"Zeitlimit nur für Menschen; Spieler {playerId} ist {state.Players[playerId].Kind}.");
        }

        if (state.Phase == GamePhase.AwaitDefense)
        {
            return GameRules.Fail(ActionErrors.AwaitingDefense, "Der Verteidiger wählt noch; das Zugende folgt danach.");
        }

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        state = Settle(state, playerId, events);
        events.Add(new TurnTimedOut(playerId, state.Turn));
        return Success(Advance(map, state, playerId, random, events), events);
    }

    /// <summary>GR-S-11/E-31: Offenes erledigen. Kartentausch entfällt; offenes Nachrücken bleibt bei der Mindestzahl; offener Angriff entfällt ungewürfelt.</summary>
    private static GameState Settle(GameState state, int playerId, ImmutableArray<GameEvent>.Builder events)
    {
        state = PlaceRoundRobin(state, playerId, state.PlacementQuota, events);
        return state with { Occupation = null, PendingAttack = null };
    }

    /// <summary>Nächster Setzschritt bzw. Zugwechsel (setzt die Zwangszugenden des Sitzes zurück).</summary>
    private static GameState Advance(MapDefinition map, GameState state, int playerId, IRandomSource random, ImmutableArray<GameEvent>.Builder events)
    {
        (GameState State, ImmutableArray<GameEvent> Events) advanced = state.Phase == GamePhase.InitialPlacement
            ? PlacementRules.BeginInitialPlacement(map, state with { PlacementQuota = 0 }, state.TurnIndex + 1)
            : TurnRules.EndTurn(map, state, playerId, random);
        events.AddRange(advanced.Events);
        return advanced.State;
    }

    /// <summary>Weder ausgeschieden (GR-S-01) noch aufgegeben (GR-S-12): kommt in der Zugreihenfolge an die Reihe.</summary>
    public static bool IsActive(PlayerState player) => !player.Eliminated && !player.Resigned;

    /// <summary>E-31: reihum je 1 auf die eigenen Länder in ID-Reihenfolge; senkt Restkontingent und Quote.</summary>
    private static GameState PlaceRoundRobin(GameState state, int playerId, int armies, ImmutableArray<GameEvent>.Builder events)
    {
        if (armies <= 0)
        {
            return state;
        }

        var own = state.Territories.Where(kv => kv.Value.Owner == playerId).Select(kv => kv.Key).ToList();
        var territories = state.Territories;
        for (var i = 0; i < own.Count && i < armies; i++)
        {
            var count = (armies / own.Count) + (i < armies % own.Count ? 1 : 0);
            var placed = territories[own[i]] with { Armies = territories[own[i]].Armies + count };
            territories = territories.SetItem(own[i], placed);
            events.Add(new ArmiesPlaced(playerId, own[i], count, placed.Armies));
        }

        var player = state.Players[playerId];
        return state with
        {
            Territories = territories,
            Players = state.Players.SetItem(playerId, player with { ArmiesToPlace = player.ArmiesToPlace - armies }),
            PlacementQuota = Math.Max(0, state.PlacementQuota - armies),
        };
    }

    private static GameState End(GameState state, int winner) => state with
    {
        Phase = GamePhase.GameOver,
        Winner = winner,
        Occupation = null,
        PlacementQuota = 0,
        Players = [.. state.Players.Select(p => p with { ArmiesToPlace = 0 })],
    };

    private static EngineResult<ActionOutcome> Success(GameState state, ImmutableArray<GameEvent>.Builder events) =>
        EngineResult<ActionOutcome>.Success(new ActionOutcome(state, events.ToImmutable()));
}
