using System.Collections.Immutable;
using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Rules;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>
/// Invarianten des Zustands nach jeder angenommenen Aktion (TEST_STRATEGY: Engine-Property, hier mit festen Seeds).
/// Siehe <see cref="GameState.PlacementQuota"/>.
/// </summary>
public class StateInvariantTests
{
    public static TheoryData<int, ulong, int> Games() => new()
    {
        { 2, 1, 1 }, { 3, 2, 1 }, { 4, 3, 1 }, { 5, 4, 1 }, { 6, 5, 1 },
        { 3, 6, 2 }, { 4, 7, 3 }, { 5, 8, 5 }, { 6, 9, 4 }, { 2, 10, 40 }, { 4, 11, 40 },
    };

    [Theory]
    [MemberData(nameof(Games))]
    public void Invariants_HoldAfterEveryActionThroughFirstReinforcement(int players, ulong seed, int perTurn)
    {
        var state = NewGame(players, seed, RuleSet.Classic with { InitialPlacementPerTurn = perTurn });
        var startingTotal = state.Players.Sum(p => p.StartingArmies);
        AssertInvariants(state);

        var guard = 0;
        while (state.Phase != GamePhase.Attack)
        {
            Assert.True(guard++ < 1000, "kein Fortschritt");
            var p = state.CurrentPlayer;

            // Abwechselnd auf verschiedene eigene Länder und mit Teilmengen setzen
            var owned = state.Territories.Where(kv => kv.Value.Owner == p).Select(kv => kv.Key).ToList();
            var count = Math.Max(1, state.PlacementQuota / 2);
            var next = Apply(state, p, new PlaceArmies(owned[guard % owned.Count], count)).State;

            Assert.Equal(state.Version + 1, next.Version);
            state = next;
            AssertInvariants(state);
        }

        // Nach Setzrunde und erster Verstärkung: Startkontingente + Verstärkung des ersten Spielers stehen auf dem Brett
        var first = state.TurnOrder[0];
        var expectedBoard = startingTotal + Reinforcement.Base(state.TerritoryCount(first)) +
                            Reinforcement.Calculate(Map, state, first).ContinentBonuses.Sum(b => b.Bonus);
        Assert.Equal(expectedBoard, state.Territories.Values.Sum(t => t.Armies));
    }

    [Theory]
    [InlineData(2, 11UL, false)]
    [InlineData(3, 12UL, false)]
    [InlineData(4, 13UL, false)]
    [InlineData(6, 14UL, false)]
    [InlineData(3, 12UL, true)] // GR-A-08: manuelle Verteidigung, Verteidiger wählt abwechselnd 1 und 2
    [InlineData(6, 14UL, true)]
    public void Invariants_HoldThroughAnAttackPhaseWithRealDice(int players, ulong seed, bool manual)
    {
        // Einfacher Bot: greift aus dem stärksten Land das schwächste fremde Nachbarland an, rückt mit dem Maximum nach,
        // höchstens 40 Aktionen, dann Ende der Angriffsphase.
        var state = InAttackPhase(players, seed);
        if (manual)
        {
            // alle Sitze menschlich, damit jeder Verteidiger wählt
            state = state with
            {
                Rules = state.Rules with { DefenderDice = DefenderDiceRule.Manual },
                Players = [.. state.Players.Select(pl => pl with { Kind = SeatKind.Human })],
            };

            // je Land mindestens 2 Einheiten, damit Verteidiger eine echte Wahl haben; der Angreifer erhält Reserven
            var strongest = state.Territories.Where(kv => kv.Value.Owner == state.CurrentPlayer).MaxBy(kv => kv.Value.Armies).Key;
            state = state with
            {
                Territories = state.Territories
                    .ToImmutableSortedDictionary(kv => kv.Key, kv => kv.Value with { Armies = Math.Max(2, kv.Value.Armies) }, StringComparer.Ordinal)
                    .SetItem(strongest, state.Territories[strongest] with { Armies = 30 }),
            };
        }

        var p = state.CurrentPlayer;
        var waits = 0;
        var armiesBefore = state.Territories.Values.Sum(t => t.Armies);
        var lost = 0;
        var rounds = 0;
        var conquests = 0;
        AssertInvariants(state);

        for (var i = 0; i < 40 && state.Phase is GamePhase.Attack or GamePhase.Occupy or GamePhase.AwaitDefense; i++)
        {
            ActionOutcome outcome;
            if (state.Phase == GamePhase.Occupy)
            {
                outcome = Apply(state, p, new Occupy(state.Occupation!.MaxArmies));
            }
            else if (state.Phase == GamePhase.AwaitDefense)
            {
                waits++;
                outcome = Apply(state, state.PendingAttack!.DefenderId, new ChooseDefense(1 + (waits % 2)));
                lost += outcome.Events.OfType<DiceRolled>().Sum(d => d.AttackerLosses + d.DefenderLosses);
                rounds += outcome.Events.OfType<DiceRolled>().Count();
                conquests += outcome.Events.OfType<TerritoryConquered>().Count();
            }
            else
            {
                var options = state.Territories
                    .Where(kv => kv.Value.Owner == p && kv.Value.Armies >= 2)
                    .SelectMany(kv => Map.NeighborsOf(kv.Key).Where(n => state.Territories[n].Owner != p).Select(n => (From: kv.Key, To: n)))
                    .OrderByDescending(o => state.Territories[o.From].Armies)
                    .ThenBy(o => state.Territories[o.To].Armies)
                    .ThenBy(o => o.From, StringComparer.Ordinal)
                    .ThenBy(o => o.To, StringComparer.Ordinal)
                    .ToList();
                if (options.Count == 0)
                {
                    break;
                }

                var (from, to) = options[0];
                outcome = Apply(state, p, new Attack(from, to, Combat.MaxAttackDice(state.Territories[from].Armies)));
                lost += outcome.Events.OfType<DiceRolled>().Sum(d => d.AttackerLosses + d.DefenderLosses);
                rounds += outcome.Events.OfType<DiceRolled>().Count();
                conquests += outcome.Events.OfType<TerritoryConquered>().Count();
            }

            Assert.Equal(state.Version + 1, outcome.State.Version);
            state = outcome.State;
            AssertInvariants(state);
            Assert.Equal(armiesBefore - lost, state.Territories.Values.Sum(t => t.Armies)); // Einheiten entstehen nicht neu
        }

        if (state.Phase == GamePhase.Occupy)
        {
            state = Apply(state, p, new Occupy(state.Occupation!.MinArmies)).State;
        }

        // Der Test ist nur aussagekräftig, wenn wirklich gewürfelt und erobert wurde (Occupy-Zweig abgedeckt).
        Assert.True(rounds > 0, "Bot hat nicht angegriffen");
        Assert.True(conquests > 0, "Bot hat nichts erobert");
        Assert.True(!manual || waits > 0, "Keine manuelle Verteidigung erreicht");

        state = Apply(state, p, new EndAttack()).State;
        Assert.Equal(GamePhase.Fortify, state.Phase);
        AssertInvariants(state);
    }

    private static void AssertInvariants(GameState s)
    {
        // Jedes Land hat einen gültigen Besitzer und mindestens 1 Einheit
        Assert.All(s.Territories.Values, t =>
        {
            Assert.InRange(t.Owner, 0, s.Players.Length - 1);
            Assert.True(t.Armies >= 1);
        });

        var active = s.Players[s.CurrentPlayer];
        if (s.Phase != GamePhase.AwaitDefense)
        {
            Assert.Null(s.PendingAttack);
        }

        switch (s.Phase)
        {
            case GamePhase.AwaitDefense:
                // GR-A-08: offener Angriff des aktiven Spielers auf einen anderen, noch nicht gewürfelt
                var a = Assert.IsType<PendingAttack>(s.PendingAttack);
                Assert.Null(s.Occupation);
                Assert.Equal(0, s.PlacementQuota);
                Assert.Equal(s.CurrentPlayer, s.Territories[a.From].Owner);
                Assert.Equal(a.DefenderId, s.Territories[a.To].Owner);
                Assert.NotEqual(s.CurrentPlayer, a.DefenderId);
                Assert.InRange(a.AttackerDice, 1, Combat.MaxAttackDice(s.Territories[a.From].Armies));
                Assert.True(s.Territories[a.To].Armies >= 2);
                break;
            case GamePhase.InitialPlacement:
                Assert.Equal(0, s.Turn);
                Assert.InRange(s.PlacementQuota, 1, Math.Min(s.Rules.InitialPlacementPerTurn, active.ArmiesToPlace));
                Assert.All(s.Players, p => Assert.Equal(p.StartingArmies, p.ArmiesToPlace + s.ArmiesOnBoard(p.Id)));
                break;
            case GamePhase.Reinforce:
                Assert.True(s.Turn >= 1);
                Assert.True(s.PlacementQuota >= 1);
                Assert.Equal(s.PlacementQuota, active.ArmiesToPlace);
                Assert.All(s.Players.Where(p => p.Id != active.Id), p => Assert.Equal(0, p.ArmiesToPlace));
                break;
            case GamePhase.ForcedTrade:
                Assert.Equal(s.PlacementQuota, active.ArmiesToPlace);
                Assert.Null(s.Occupation);
                break;
            case GamePhase.Occupy:
                var o = Assert.IsType<PendingOccupation>(s.Occupation);
                Assert.True(s.ConqueredThisTurn);
                Assert.Equal(s.CurrentPlayer, s.Territories[o.To].Owner);
                Assert.Equal(s.CurrentPlayer, s.Territories[o.From].Owner);
                Assert.InRange(o.MinArmies, 1, o.MaxArmies);
                Assert.Equal(0, s.PlacementQuota);
                break;
            default:
                Assert.Null(s.Occupation);
                Assert.Equal(0, s.PlacementQuota);
                Assert.All(s.Players, p => Assert.Equal(0, p.ArmiesToPlace));
                break;
        }
    }
}
