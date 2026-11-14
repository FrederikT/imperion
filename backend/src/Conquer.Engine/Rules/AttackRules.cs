using System.Collections.Immutable;
using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.Randomness;
using Conquer.Engine.State;

namespace Conquer.Engine.Rules;

/// <summary>
/// Angriff (GR-A-01 … GR-A-06): Kampfrunde, Eroberung, Nachrücken, Ende der Angriffsphase.
/// Interne Bausteine von <see cref="GameRules"/>; Version und Zufallszustand setzt Apply.
/// </summary>
internal static class AttackRules
{
    public static EngineResult<ActionOutcome> Attack(MapDefinition map, GameState state, int playerId, Attack action, IRandomSource random)
    {
        if (TurnRules.RequireTurnAndPhase(state, playerId, GamePhase.Attack) is { } error)
        {
            return error;
        }

        if (action.From is null || !state.Territories.TryGetValue(action.From, out var source) ||
            action.To is null || !state.Territories.TryGetValue(action.To, out var target))
        {
            return GameRules.Fail(ActionErrors.UnknownTerritory, $"Unbekanntes Land '{action.From}' oder '{action.To}'.");
        }

        // GR-A-01
        if (source.Owner != playerId)
        {
            return GameRules.Fail(ActionErrors.NotOwner, $"Land '{action.From}' gehört nicht Spieler {playerId}.");
        }

        if (target.Owner == playerId)
        {
            return GameRules.Fail(ActionErrors.OwnTarget, $"Land '{action.To}' gehört dem Angreifer selbst.");
        }

        if (!map.AreAdjacent(action.From, action.To))
        {
            return GameRules.Fail(ActionErrors.NotAdjacent, $"'{action.From}' und '{action.To}' sind nicht benachbart.");
        }

        if (source.Armies < 2)
        {
            return GameRules.Fail(ActionErrors.TooFewArmies, $"Angriff braucht mindestens 2 Einheiten in '{action.From}'.");
        }

        // GR-A-02
        var maxDice = Combat.MaxAttackDice(source.Armies);
        if (action.Dice < 1 || action.Dice > maxDice)
        {
            return GameRules.Fail(ActionErrors.InvalidDice, $"Würfelzahl muss zwischen 1 und {maxDice} liegen, angegeben: {action.Dice}.");
        }

        // GR-A-03 (E-6): die Engine fragt die Verteidigungsstrategie und prüft deren Antwort.
        var defenderId = target.Owner;
        var defenderDice = DefenderStrategy(state, defenderId).ChooseDice(state, action.To, action.Dice);
        if (defenderDice < 1 || defenderDice > Combat.MaxDefenseDice(target.Armies))
        {
            throw new InvalidOperationException($"Verteidigungsstrategie lieferte ungültige Würfelzahl {defenderDice}.");
        }

        // GR-A-04
        var round = Combat.Roll(random, action.Dice, defenderDice);
        var newFrom = source with { Armies = source.Armies - round.AttackerLosses };
        var newTo = target with { Armies = target.Armies - round.DefenderLosses };
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.Add(new DiceRolled(playerId, defenderId, action.From, action.To, round.AttackerDice, round.DefenderDice,
            round.AttackerLosses, round.DefenderLosses));

        if (newTo.Armies > 0)
        {
            // GR-A-05: weitere Angriffe möglich
            var next = state with { Territories = state.Territories.SetItem(action.From, newFrom).SetItem(action.To, newTo) };
            return Success(next, events);
        }

        // GR-A-06: erobert. Die Mindestzahl (Würfel der letzten Runde) rückt sofort nach, damit kein Land ohne
        // Einheiten ist; mit Occupy wählt der Angreifer die Gesamtzahl bis Quellland − 1. Bis dahin ist nur Occupy möglich.
        // Der Angreifer verliert in der erobernden Runde nie Einheiten, daher gilt MinArmies ≤ MaxArmies.
        var occupation = new PendingOccupation(action.From, action.To, action.Dice, newFrom.Armies - 1);
        var conquered = state with
        {
            Territories = state.Territories
                .SetItem(action.From, newFrom with { Armies = newFrom.Armies - action.Dice })
                .SetItem(action.To, new TerritoryState(playerId, action.Dice)),
            Phase = GamePhase.Occupy,
            Occupation = occupation,
            ConqueredThisTurn = true,
        };
        events.Add(new TerritoryConquered(playerId, defenderId, action.From, action.To, occupation.MinArmies, occupation.MaxArmies));

        // GR-S-01: Wer kein Land mehr hat, scheidet aus.
        if (conquered.TerritoryCount(defenderId) == 0)
        {
            var defender = conquered.Players[defenderId];
            conquered = conquered with { Players = conquered.Players.SetItem(defenderId, defender with { Eliminated = true, ArmiesToPlace = 0 }) };
            events.Add(new PlayerEliminated(defenderId, playerId));

            // GR-S-05: Missionen auf diese Farbe wechseln für alle anderen zum Ersatzauftrag
            var missionChange = MissionRules.OnEliminated(map, conquered, defenderId, playerId);
            conquered = missionChange.State;
            events.AddRange(missionChange.Events);

            // GR-K-05: Handkarten gehen an den Eliminierer (auch beim Sieg, damit der Endzustand vollständig ist).
            var transfer = CardRules.TransferHand(conquered, defenderId, playerId);
            conquered = transfer.State;
            if (transfer.Event is not null)
            {
                events.Add(transfer.Event);
            }
        }

        // GR-S-02: Sieg sofort bei der Eroberung; ein Nachrücken ist dann nicht mehr nötig.
        if (VictoryRules.For(conquered).Winner(map, conquered) is { } winner)
        {
            events.Add(new PhaseChanged(playerId, GamePhase.Attack, GamePhase.GameOver));
            events.Add(new GameWon(winner, conquered.Turn));
            return Success(conquered with { Phase = GamePhase.GameOver, Occupation = null, Winner = winner }, events);
        }

        events.Add(new PhaseChanged(playerId, GamePhase.Attack, GamePhase.Occupy));
        return Success(conquered, events);
    }

    public static EngineResult<ActionOutcome> Occupy(GameState state, int playerId, Occupy action)
    {
        if (TurnRules.RequireTurnAndPhase(state, playerId, GamePhase.Occupy) is { } error)
        {
            return error;
        }

        var occupation = state.Occupation ?? throw new InvalidOperationException("Phase Occupy ohne offenes Nachrücken.");
        if (action.Armies < occupation.MinArmies || action.Armies > occupation.MaxArmies)
        {
            return GameRules.Fail(ActionErrors.InvalidCount,
                $"Nachrücken mit {occupation.MinArmies} bis {occupation.MaxArmies} Einheiten, angegeben: {action.Armies}.");
        }

        // Die Mindestzahl steht schon im Zielland; nachgezogen wird nur der Rest.
        var extra = action.Armies - occupation.MinArmies;
        var source = state.Territories[occupation.From];
        var target = state.Territories[occupation.To];
        var next = state with
        {
            Territories = state.Territories
                .SetItem(occupation.From, source with { Armies = source.Armies - extra })
                .SetItem(occupation.To, target with { Armies = target.Armies + extra }),
            Phase = GamePhase.Attack,
            Occupation = null,
        };

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.Add(new ArmiesMoved(playerId, occupation.From, occupation.To, action.Armies));

        // GR-K-05: nach einer Eliminierung mit 6 oder mehr Karten zuerst nachrücken, dann sofort tauschen.
        // 6 Karten entstehen im Zug nur durch eine Übergabe: Nach der Verstärkung hat der Spieler höchstens 4
        // (GR-V-03), und gezogen wird erst am Zugende (GR-A-07).
        if (next.Hands[playerId].Length >= CardRules.ForcedTradeHandSize)
        {
            events.Add(new PhaseChanged(playerId, GamePhase.Occupy, GamePhase.ForcedTrade));
            return Success(next with { Phase = GamePhase.ForcedTrade, PlacementQuota = 0 }, events);
        }

        events.Add(new PhaseChanged(playerId, GamePhase.Occupy, GamePhase.Attack));
        return Success(next, events);
    }

    public static EngineResult<ActionOutcome> EndAttack(GameState state, int playerId)
    {
        if (TurnRules.RequireTurnAndPhase(state, playerId, GamePhase.Attack) is { } error)
        {
            return error;
        }

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.Add(new PhaseChanged(playerId, GamePhase.Attack, GamePhase.Fortify));
        return Success(state with { Phase = GamePhase.Fortify }, events);
    }

    /// <summary>Strategie je Verteidiger; vorerst nur der Standard aus dem RuleSet (E-6).</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1859", Justification = "Erweiterungsstelle für weitere Strategien (ADR-0005)")]
    private static IDefenderDiceStrategy DefenderStrategy(GameState state, int defenderId) => state.Rules.DefenderDice switch
    {
        DefenderDiceRule.AutomaticMax => AutomaticMaxDefender.Instance,
        _ => throw new InvalidOperationException($"Verteidigungsregel {state.Rules.DefenderDice} für Spieler {defenderId} ist nicht implementiert."),
    };

    private static EngineResult<ActionOutcome> Success(GameState state, ImmutableArray<GameEvent>.Builder events) =>
        EngineResult<ActionOutcome>.Success(new ActionOutcome(state, events.ToImmutable()));
}
