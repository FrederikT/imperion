using System.Collections.Immutable;
using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.State;

namespace Conquer.Engine.Rules;

/// <summary>
/// Setzen von Einheiten: GR-G-05 initiale Setzrunde, GR-V-04 Verstärkungen vor dem Angriff, sowie der Zugbeginn
/// mit Verstärkung (GR-V-01/GR-V-02). Interne Bausteine von <see cref="GameRules"/>; die Version setzt Apply.
/// </summary>
internal static class PlacementRules
{
    public static EngineResult<ActionOutcome> Place(MapDefinition map, GameState state, int playerId, PlaceArmies action)
    {
        // Reihenfolge: zuerst „nicht am Zug“ (für Clients die nützlichste Meldung), dann die Phase.
        if (playerId != state.CurrentPlayer)
        {
            return GameRules.Fail(ActionErrors.NotYourTurn, $"Spieler {state.CurrentPlayer} ist an der Reihe, nicht {playerId}.");
        }

        if (state.Phase is not (GamePhase.InitialPlacement or GamePhase.Reinforce or GamePhase.ForcedTrade))
        {
            return GameRules.Fail(ActionErrors.WrongPhase, $"Setzen ist in Phase {state.Phase} nicht erlaubt.");
        }

        // GR-V-03 / GR-K-05: mit 5 oder mehr Handkarten muss zuerst getauscht werden.
        if (CardRules.TradeRequired(state, playerId))
        {
            return GameRules.Fail(ActionErrors.TradeRequired, "Mit 5 oder mehr Handkarten muss zuerst getauscht werden.");
        }

        if (action.TerritoryId is null || !state.Territories.TryGetValue(action.TerritoryId, out var territory))
        {
            return GameRules.Fail(ActionErrors.UnknownTerritory, $"Unbekanntes Land '{action.TerritoryId}'.");
        }

        if (territory.Owner != playerId)
        {
            return GameRules.Fail(ActionErrors.NotOwner, $"Land '{action.TerritoryId}' gehört nicht Spieler {playerId}.");
        }

        if (action.Count < 1 || action.Count > state.PlacementQuota)
        {
            return GameRules.Fail(ActionErrors.InvalidCount, $"Anzahl muss zwischen 1 und {state.PlacementQuota} liegen, angegeben: {action.Count}.");
        }

        var player = state.Players[playerId];
        var placed = territory with { Armies = territory.Armies + action.Count };
        var next = state with
        {
            Territories = state.Territories.SetItem(action.TerritoryId, placed),
            Players = state.Players.SetItem(playerId, player with { ArmiesToPlace = player.ArmiesToPlace - action.Count }),
            PlacementQuota = state.PlacementQuota - action.Count,
        };
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.Add(new ArmiesPlaced(playerId, action.TerritoryId, action.Count, placed.Armies));

        if (next.PlacementQuota > 0)
        {
            return Success(next, events);
        }

        if (state.Phase == GamePhase.InitialPlacement)
        {
            // GR-G-05: reihum weiter beim nächsten Spieler mit Restkontingent. GR-S-11: Setzschritt normal beendet.
            next = next with { Players = next.Players.SetItem(playerId, next.Players[playerId] with { StalledTurns = 0 }) };
            var advanced = BeginInitialPlacement(map, next, fromIndex: next.TurnIndex + 1);
            events.AddRange(advanced.Events);
            return Success(advanced.State, events);
        }

        // GR-V-04: Erst wenn alle Verstärkungen gesetzt sind, beginnt die Angriffsphase; nach dem Pflichttausch
        // (GR-K-05) geht sie weiter.
        events.Add(new PhaseChanged(playerId, state.Phase, GamePhase.Attack));
        return Success(next with { Phase = GamePhase.Attack }, events);
    }

    /// <summary>
    /// GR-G-05: Ab <paramref name="fromIndex"/> (zyklisch) den nächsten Spieler mit Restkontingent an die Reihe nehmen;
    /// Spieler ohne Rest werden übersprungen. Haben alle gesetzt, beginnt Zug 1 beim Ersten der Zugreihenfolge.
    /// </summary>
    public static (GameState State, ImmutableArray<GameEvent> Events) BeginInitialPlacement(MapDefinition map, GameState state, int fromIndex)
    {
        var count = state.TurnOrder.Length;
        for (var step = 0; step < count; step++)
        {
            var index = (fromIndex + step) % count;
            var player = state.Players[state.TurnOrder[index]];
            if (player.ArmiesToPlace > 0)
            {
                var quota = Math.Min(state.Rules.InitialPlacementPerTurn, player.ArmiesToPlace);
                return (state with { TurnIndex = index, PlacementQuota = quota },
                        [new PlacementTurnStarted(player.Id, quota)]);
            }
        }

        // GR-S-12: Wer in der Setzrunde aufgegeben hat, beginnt Zug 1 nicht.
        var first = Enumerable.Range(0, count).First(i => StallRules.IsActive(state.Players[state.TurnOrder[i]]));
        var started = StartTurn(map, state with { PlacementQuota = 0 }, turnIndex: first, turn: 1);
        return (started.State, [new InitialPlacementCompleted(), .. started.Events]);
    }

    /// <summary>Zugbeginn: Phase Verstärken mit berechneter Verstärkung (GR-V-01/GR-V-02).</summary>
    /// <remarks>
    /// Ausgeschiedene Spieler (GR-S-01) kommen hier nie an; <c>TurnRules.EndTurn</c> überspringt sie. Verstärkung ist
    /// wegen GR-V-01 immer ≥ 3, eine Quote 0 kommt daher nicht vor. Der neutrale Sitz (GR-G-07) steht nicht in der
    /// Zugreihenfolge und kommt daher weder hier noch in <see cref="BeginInitialPlacement"/> an die Reihe.
    /// </remarks>
    public static (GameState State, ImmutableArray<GameEvent> Events) StartTurn(MapDefinition map, GameState state, int turnIndex, int turn)
    {
        var playerId = state.TurnOrder[turnIndex];
        var reinforcement = Reinforcement.Calculate(map, state, playerId);
        var player = state.Players[playerId];
        var next = state with
        {
            Phase = GamePhase.Reinforce,
            TurnIndex = turnIndex,
            Turn = turn,
            PlacementQuota = reinforcement.Total,
            Occupation = null,
            ConqueredThisTurn = false,
            FortifiedThisTurn = false,
            TradeBonusUsedThisTurn = false,
            Players = state.Players.SetItem(playerId, player with { ArmiesToPlace = reinforcement.Total }),
        };

        return (next,
        [
            new TurnStarted(playerId, turn),
            new ReinforcementsGranted(playerId, reinforcement.Base, reinforcement.ContinentBonuses, reinforcement.Total),
        ]);
    }

    private static EngineResult<ActionOutcome> Success(GameState state, ImmutableArray<GameEvent>.Builder events) =>
        EngineResult<ActionOutcome>.Success(new ActionOutcome(state, events.ToImmutable()));
}
