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

        var defenderId = target.Owner;

        // GR-A-08 (E-28): Manuell wählt nur ein Mensch mit echter Wahl (≥ 2 Einheiten); gewürfelt wird erst danach.
        if (WaitsForDefender(state, defenderId, target))
        {
            var pending = new PendingAttack(action.From, action.To, action.Dice, defenderId);
            var waiting = ImmutableArray.CreateBuilder<GameEvent>();
            waiting.Add(new DefenseRequested(playerId, defenderId, action.From, action.To, action.Dice));
            waiting.Add(new PhaseChanged(playerId, GamePhase.Attack, GamePhase.AwaitDefense));
            return Success(state with { Phase = GamePhase.AwaitDefense, PendingAttack = pending }, waiting);
        }

        // GR-A-03 (E-6): die Engine fragt die Verteidigungsstrategie und prüft deren Antwort.
        var defenderDice = AutomaticMaxDefender.Instance.ChooseDice(state, action.To, action.Dice);
        return Resolve(map, state, playerId, action.From, action.To, action.Dice, defenderDice, random);
    }

    /// <summary>GR-A-08: Würfelwahl des Verteidigers eines offenen Angriffs.</summary>
    public static EngineResult<ActionOutcome> ChooseDefense(MapDefinition map, GameState state, int playerId, ChooseDefense action, IRandomSource random)
    {
        if (state.Phase != GamePhase.AwaitDefense || state.PendingAttack is not { } pending)
        {
            return GameRules.Fail(ActionErrors.WrongPhase, $"Verteidigen ist in Phase {state.Phase} nicht möglich.");
        }

        if (playerId != pending.DefenderId)
        {
            return GameRules.Fail(ActionErrors.NotDefender, $"Spieler {pending.DefenderId} verteidigt, nicht {playerId}.");
        }

        var max = Combat.MaxDefenseDice(state.Territories[pending.To].Armies);
        if (action.Dice < 1 || action.Dice > max)
        {
            return GameRules.Fail(ActionErrors.InvalidDice, $"Würfelzahl muss zwischen 1 und {max} liegen, angegeben: {action.Dice}.");
        }

        return ResolvePending(map, state, pending, action.Dice, random);
    }

    /// <summary>GR-A-08: Zeitlimit abgelaufen; automatisch das Maximum (E-6).</summary>
    public static EngineResult<ActionOutcome> ResolveDefense(MapDefinition map, GameState state, IRandomSource random)
    {
        if (state.Phase != GamePhase.AwaitDefense || state.PendingAttack is not { } pending)
        {
            return GameRules.Fail(ActionErrors.WrongPhase, $"Kein offener Angriff in Phase {state.Phase}.");
        }

        return ResolvePending(map, state, pending, AutomaticMaxDefender.Instance.ChooseDice(state, pending.To, pending.AttackerDice), random);
    }

    private static EngineResult<ActionOutcome> ResolvePending(MapDefinition map, GameState state, PendingAttack pending, int defenderDice, IRandomSource random)
    {
        var attacker = state.CurrentPlayer;
        var resumed = state with { Phase = GamePhase.Attack, PendingAttack = null };
        var result = Resolve(map, resumed, attacker, pending.From, pending.To, pending.AttackerDice, defenderDice, random);
        if (!result.IsSuccess)
        {
            return result;
        }

        var events = result.Value.Events.Insert(0, new PhaseChanged(attacker, GamePhase.AwaitDefense, GamePhase.Attack));
        return EngineResult<ActionOutcome>.Success(result.Value with { Events = events });
    }

    private static bool WaitsForDefender(GameState state, int defenderId, TerritoryState target) =>
        state.Rules.DefenderDice == DefenderDiceRule.Manual
        && state.Players[defenderId] is { Kind: SeatKind.Human, Resigned: false }
        && Combat.MaxDefenseDice(target.Armies) > 1;

    /// <summary>GR-A-04 … GR-A-06: eine Kampfrunde mit festgelegten Würfelzahlen auswerten (sofort oder nach GR-A-08).</summary>
    private static EngineResult<ActionOutcome> Resolve(MapDefinition map, GameState state, int playerId, string from, string to, int attackerDice,
        int defenderDice, IRandomSource random)
    {
        var source = state.Territories[from];
        var target = state.Territories[to];
        var defenderId = target.Owner;
        if (defenderDice < 1 || defenderDice > Combat.MaxDefenseDice(target.Armies))
        {
            throw new InvalidOperationException($"Ungültige Würfelzahl des Verteidigers {defenderDice}.");
        }

        var action = new Attack(from, to, attackerDice);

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

    /// <summary>GR-B-05 (E-47): zurück zum Angriff, solange in diesem Zug noch nicht bewegt wurde.</summary>
    public static EngineResult<ActionOutcome> ResumeAttack(GameState state, int playerId)
    {
        if (TurnRules.RequireTurnAndPhase(state, playerId, GamePhase.Fortify) is { } error)
        {
            return error;
        }

        if (state.FortifiedThisTurn)
        {
            return GameRules.Fail(ActionErrors.AlreadyMoved, "Nach einer Bewegung geht es nicht zurück zum Angriff.");
        }

        var events = ImmutableArray.CreateBuilder<GameEvent>();
        events.Add(new PhaseChanged(playerId, GamePhase.Fortify, GamePhase.Attack));
        return Success(state with { Phase = GamePhase.Attack }, events);
    }

    private static EngineResult<ActionOutcome> Success(GameState state, ImmutableArray<GameEvent>.Builder events) =>
        EngineResult<ActionOutcome>.Success(new ActionOutcome(state, events.ToImmutable()));
}
