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

        // GR-S-11: Offenes erledigen. Kartentausch entfällt; offenes Nachrücken bleibt bei der Mindestzahl (steht schon dort).
        state = PlaceRoundRobin(state, playerId, state.PlacementQuota, events);
        // Offener Angriff (GR-A-08) entfällt ungewürfelt.
        state = state with { Occupation = null, PendingAttack = null };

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
        (GameState State, ImmutableArray<GameEvent> Events) advanced = state.Phase == GamePhase.InitialPlacement
            ? PlacementRules.BeginInitialPlacement(map, state with { PlacementQuota = 0 }, state.TurnIndex + 1)
            : TurnRules.EndTurn(map, state, playerId, random);
        events.AddRange(advanced.Events);
        var next = advanced.State;
        next = next with { Players = next.Players.SetItem(playerId, next.Players[playerId] with { StalledTurns = stalled }) };
        return Success(next, events);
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
