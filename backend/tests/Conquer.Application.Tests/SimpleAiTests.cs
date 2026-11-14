using System.Diagnostics;
using Conquer.Application.Ai;
using Conquer.Application.Views;
using Conquer.Engine;
using Conquer.Engine.Actions;
using Conquer.Engine.Rules;
using Conquer.Engine.Setup;
using Conquer.Engine.State;

namespace Conquer.Application.Tests;

/// <summary>AI.md „Tests“: KI gegen KI mit festen Seeds, jede Aktion von der Engine validiert, kein Endlosspiel.</summary>
public class SimpleAiTests
{
    private const int ActionLimit = 30_000;

    private sealed record Result(int Winner, int Turn, int Actions, string Canonical, double AverageMs, double SlowestMs);

    private static Result Play(int players, ulong seed, RuleSet? rules = null)
    {
        var seats = Enumerable.Range(1, players).Select(c => new SeatDefinition(SeatKind.Ai, c)).ToArray();
        var state = GameSetup.Create(TestGame.Map, seats, rules ?? RuleSet.Classic, seed).Value.State;
        var names = seats.Select((_, i) => $"KI {i + 1}").ToArray();
        // Eigene Zufallsquelle je Sitz, getrennt vom Spielzufall
        var ais = seats.Select((_, i) => new SimpleAi(seed * 31 + (ulong)i)).ToArray();
        var actions = 0;
        var total = TimeSpan.Zero;
        var slowest = TimeSpan.Zero;

        while (state.Phase != GamePhase.GameOver)
        {
            Assert.True(++actions <= ActionLimit, $"Partie endet nicht (Zug {state.Turn}, {players} Spieler, Seed {seed})");
            var seat = state.CurrentPlayer;
            var view = ViewFactory.Create(Guid.Empty, TestGame.Map, state, names, seat);

            var watch = Stopwatch.StartNew();
            var action = ais[seat].NextAction(TestGame.Map, view);
            watch.Stop();
            total += watch.Elapsed;
            if (actions > 50 && watch.Elapsed > slowest)
            {
                slowest = watch.Elapsed; // die ersten Aufrufe enthalten JIT-Zeit
            }

            var result = GameRules.Apply(TestGame.Map, state, seat, action);
            Assert.True(result.IsSuccess, $"KI-Aktion abgelehnt: {action} → {result.Error?.Code} {result.Error?.Message} (Seed {seed}, Zug {state.Turn})");
            state = result.Value.State;
        }

        return new Result(state.Winner!.Value, state.Turn, actions, state.ToCanonicalString(), total.TotalMilliseconds / actions, slowest.TotalMilliseconds);
    }

    public static TheoryData<int, ulong> HundredGames()
    {
        var data = new TheoryData<int, ulong>();
        for (var i = 0; i < 100; i++)
        {
            data.Add(2 + (i % 5), (ulong)(1000 + i));
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(HundredGames))]
    public void AiVersusAi_FinishesWithoutRejectedActions(int players, ulong seed)
    {
        var result = Play(players, seed);

        Assert.InRange(result.Winner, 0, players - 1);
        Assert.True(result.AverageMs < 5, $"Durchschnitt {result.AverageMs:F2} ms je Entscheidung");
    }

    [Theory]
    [InlineData(3, 2001UL)]
    [InlineData(4, 2002UL)]
    [InlineData(2, 2003UL)]
    [InlineData(5, 2004UL)]
    public void AiVersusAi_WithAllSelectableOptions(int players, ulong seed)
    {
        var rules = RuleSet.Classic with { Victory = VictoryRule.Missions, CardValues = CardValueRule.Fixed, Jokers = JokerRule.Classic };

        var result = Play(players, seed, rules);

        Assert.InRange(result.Winner, 0, players - 1);
    }

    [Fact]
    public void AiIsDeterministicForSeed()
    {
        Assert.Equal(Play(3, 77).Canonical, Play(3, 77).Canonical);
    }

    [Fact]
    public void DecisionsStayWithinTheTimeBudget()
    {
        // AI.md: ≤ 50 ms je Entscheidung auf dem Server (großzügig gemessen, ohne JIT-Anlauf)
        var result = Play(6, 3001);

        Assert.True(result.SlowestMs < 50, $"langsamste Entscheidung {result.SlowestMs:F1} ms");
    }

    [Fact]
    public void AiUsesOnlyTheViewOfItsSeat()
    {
        // Strukturell: Die Schnittstelle bekommt nur PlayerView (ohne Zufallszustand, Stapel, fremde Hände/Missionen).
        var parameters = typeof(IAiPlayer).GetMethod(nameof(IAiPlayer.NextAction))!.GetParameters().Select(p => p.ParameterType);
        Assert.DoesNotContain(typeof(GameState), parameters);
        Assert.Contains(typeof(PlayerView), parameters);
    }

    [Fact]
    public void AttacksOnlyWithAMarginOfTwo()
    {
        // Alle Länder mit 3 Einheiten, ein eigenes Frontland mit 4: kein Angriff (4 < 3 + 2); mit 5 schon, von dort aus.
        var state = GameSetup.Create(TestGame.Map, [new(SeatKind.Ai, 1), new(SeatKind.Ai, 2)], RuleSet.Classic, 9).Value.State;
        while (state.Phase != GamePhase.Attack)
        {
            state = GameRules.Apply(TestGame.Map, state, state.CurrentPlayer, TestGame.NextSimpleAction(state)).Value.State;
        }
        var me = state.CurrentPlayer;
        var territories = state.Territories.ToDictionary(kv => kv.Key, kv => kv.Value with { Armies = 3 });
        var source = territories.First(kv => kv.Value.Owner == me && TestGame.Map.NeighborsOf(kv.Key).Any(n => territories[n].Owner != me)).Key;
        var target = TestGame.Map.NeighborsOf(source).First(n => territories[n].Owner != me);
        territories[source] = territories[source] with { Armies = 4 };
        var arranged = state with { Territories = System.Collections.Immutable.ImmutableSortedDictionary.CreateRange(StringComparer.Ordinal, territories) };

        var noAttack = new SimpleAi(1).NextAction(TestGame.Map, ViewFactory.Create(Guid.Empty, TestGame.Map, arranged, ["A", "B"], me));
        Assert.IsType<EndAttack>(noAttack);

        territories[source] = territories[source] with { Armies = 5 };
        arranged = arranged with { Territories = System.Collections.Immutable.ImmutableSortedDictionary.CreateRange(StringComparer.Ordinal, territories) };
        var attack = Assert.IsType<Attack>(new SimpleAi(1).NextAction(TestGame.Map, ViewFactory.Create(Guid.Empty, TestGame.Map, arranged, ["A", "B"], me)));
        Assert.Equal((source, 3), (attack.From, attack.Dice));
        Assert.NotEqual(me, territories[attack.To].Owner);
        Assert.Contains(target, TestGame.Map.NeighborsOf(source));
    }
}
