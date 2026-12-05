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

    private sealed record Result(int Winner, int Turn, int Actions, string Canonical, double AverageMs, double P99Ms);

    private static Result Play(int players, ulong seed, RuleSet? rules = null)
    {
        var seats = Enumerable.Range(1, players).Select(c => new SeatDefinition(SeatKind.Ai, c)).ToArray();
        var state = GameSetup.Create(TestGame.Map, seats, rules ?? RuleSet.Classic, seed).Value.State;
        var names = Enumerable.Range(0, state.Players.Length).Select(i => $"KI {i + 1}").ToArray();
        // Eigene Zufallsquelle je Sitz, getrennt vom Spielzufall
        var ais = seats.Select((_, i) => new SimpleAi(seed * 31 + (ulong)i)).ToArray();
        var actions = 0;
        var total = TimeSpan.Zero;
        var durations = new List<double>();

        while (state.Phase != GamePhase.GameOver)
        {
            Assert.True(++actions <= ActionLimit, $"Partie endet nicht (Zug {state.Turn}, {players} Spieler, Seed {seed})");
            var seat = state.CurrentPlayer;
            var view = ViewFactory.Create(Guid.Empty, TestGame.Map, state, names, seat);

            var watch = Stopwatch.StartNew();
            var action = ais[seat].NextAction(TestGame.Map, view);
            watch.Stop();
            total += watch.Elapsed;
            if (actions > 50)
            {
                durations.Add(watch.Elapsed.TotalMilliseconds); // die ersten Aufrufe enthalten JIT-Zeit
            }

            var result = GameRules.Apply(TestGame.Map, state, seat, action);
            Assert.True(result.IsSuccess, $"KI-Aktion abgelehnt: {action} → {result.Error?.Code} {result.Error?.Message} (Seed {seed}, Zug {state.Turn})");
            state = result.Value.State;
        }

        durations.Sort();
        var p99 = durations.Count == 0 ? 0 : durations[(int)(durations.Count * 0.99)];
        return new Result(state.Winner!.Value, state.Turn, actions, state.ToCanonicalString(), total.TotalMilliseconds / actions, p99);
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

    [Theory]
    [InlineData(FortifyRule.AdjacentOnce, 3, 5001UL)]
    [InlineData(FortifyRule.Unlimited, 3, 5002UL)]
    [InlineData(FortifyRule.Unlimited, 4, 5003UL)]
    public void AiVersusAi_WithFortifyOptions(FortifyRule rule, int players, ulong seed)
    {
        // 14.1: auch bei Unlimited (Zug endet nicht mit der Bewegung) beendet die KI ihren Zug selbst
        var result = Play(players, seed, RuleSet.Classic with { Fortify = rule });

        Assert.InRange(result.Winner, 0, players - 1);
    }

    [Theory]
    [InlineData(4001UL)]
    [InlineData(4002UL)]
    [InlineData(4003UL)]
    public void AiVersusAi_WithNeutralArmy(ulong seed)
    {
        // Review #37: Die KI behandelt die Neutralen als fremd; sie müssen für den Sieg erobert werden (GR-G-07)
        var result = Play(2, seed, RuleSet.Classic with { TwoPlayer = TwoPlayerRule.NeutralArmy });

        Assert.InRange(result.Winner, 0, 1);
        Assert.DoesNotContain("player=2,Neutral,0,40,0,False", result.Canonical, StringComparison.Ordinal); // ausgeschieden
    }

    [Fact]
    public void AiIsDeterministicForSeed()
    {
        Assert.Equal(Play(3, 77).Canonical, Play(3, 77).Canonical);
    }

    [Fact]
    public void DecisionsStayWithinTheTimeBudget()
    {
        // AI.md: ≤ 50 ms je Entscheidung auf dem Server. Geprüft wird das 99. Perzentil ohne JIT-Anlauf, damit ein
        // einzelner GC-Lauf auf einem geteilten CI-Läufer den Test nicht sporadisch reißt (Review #32).
        var result = Play(6, 3001);

        Assert.True(result.P99Ms < 50, $"99. Perzentil {result.P99Ms:F1} ms");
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
        Assert.Equal(3, territories[attack.To].Armies);
        Assert.Contains(attack.To, TestGame.Map.NeighborsOf(source));
    }

    // ------------------------------------------------------------------ gezielte Lagen (Review #32)

    private static (GameState State, int Me) InPhase(GamePhase phase, ulong seed = 9)
    {
        var state = GameSetup.Create(TestGame.Map, [new(SeatKind.Ai, 1), new(SeatKind.Ai, 2)], RuleSet.Classic, seed).Value.State;
        while (state.Phase != GamePhase.Attack)
        {
            state = GameRules.Apply(TestGame.Map, state, state.CurrentPlayer, TestGame.NextSimpleAction(state)).Value.State;
        }

        return (state with { Phase = phase }, state.CurrentPlayer);
    }

    private static GameState Arrange(GameState state, params (string Id, int Owner, int Armies)[] territories) =>
        state with
        {
            Territories = territories.Aggregate(state.Territories, (acc, t) => acc.SetItem(t.Id, new TerritoryState(t.Owner, t.Armies))),
        };

    private static GameAction Decide(GameState state, int me) =>
        new SimpleAi(1).NextAction(TestGame.Map, ViewFactory.Create(Guid.Empty, TestGame.Map, state, ["A", "B"], me));

    [Fact]
    public void Occupy_MovesEverythingWhenTheSourceIsSafeOtherwiseHalf()
    {
        var (state, me) = InPhase(GamePhase.Occupy);
        var other = 1 - me;
        // Ostaustralien und Neuguinea gehören uns, Westaustralien wurde von Neuguinea aus erobert
        var all = state.Territories.Keys.Select(id => (id, other, 2)).ToArray();
        state = Arrange(state, all);
        state = Arrange(state, ("new-guinea", me, 1), ("western-australia", me, 3), ("eastern-australia", me, 3), ("indonesia", me, 3));
        var safe = state with { Occupation = new PendingOccupation("new-guinea", "western-australia", 3, 8) };
        Assert.Equal(8, Assert.IsType<Occupy>(Decide(safe, me)).Armies);

        // Indonesien fremd: Neuguinea bleibt Front → max(3, ⌈8/2⌉) = 4
        var unsafeState = Arrange(safe, ("indonesia", other, 2));
        Assert.Equal(4, Assert.IsType<Occupy>(Decide(unsafeState, me)).Armies);
    }

    [Fact]
    public void Fortify_MovesTheStrongestInteriorToTheFrontOrEndsTheTurn()
    {
        var (state, me) = InPhase(GamePhase.Fortify);
        var other = 1 - me;
        state = Arrange(state, [.. state.Territories.Keys.Select(id => (id, other, 1))]);
        // Australien gehört uns: Ostaustralien ist Binnenland (nur eigene Nachbarn), Indonesien ist Front zu Siam
        state = Arrange(state, ("eastern-australia", me, 6), ("western-australia", me, 1), ("new-guinea", me, 1), ("indonesia", me, 1));

        var move = Assert.IsType<Fortify>(Decide(state, me));
        Assert.Equal(("eastern-australia", "indonesia", 5), (move.From, move.To, move.Armies));

        // Ohne Binnenland mit Einheiten: Zug beenden
        Assert.IsType<EndTurn>(Decide(Arrange(state, ("eastern-australia", me, 1)), me));
    }

    [Fact]
    public void Reinforce_PlacesInChunksAndSpreadsOnceAFrontIsSecure()
    {
        // Südamerika und Nordafrika gehören uns. Einzige Südamerika-Front ist Venezuela (20) gegen Mittelamerika (1) und
        // steht sicher; vorher bekam es wegen des Kontinentvorrangs jede Runde alles (Feedback 05.12.2026: „alles auf ein
        // Land“). Jetzt setzt die KI höchstens 3 und an die andere Front Nordafrika (E-54).
        var (state, me) = InPhase(GamePhase.Reinforce);
        var other = 1 - me;
        state = Arrange(state, [.. state.Territories.Keys.Select(id => (id, other, 1))]);
        state = Arrange(state, ("venezuela", me, 20), ("brazil", me, 1), ("peru", me, 1), ("argentina", me, 1), ("north-africa", me, 1));
        state = state with { PlacementQuota = 10, Players = state.Players.SetItem(me, state.Players[me] with { ArmiesToPlace = 10 }) };

        var place = Assert.IsType<PlaceArmies>(Decide(state, me));
        Assert.Equal(("north-africa", SimpleAi.PlacementChunk), (place.TerritoryId, place.Count));

        // Solange Venezuela nicht sicher steht, behält es den Kontinentvorrang
        Assert.Equal("venezuela", Assert.IsType<PlaceArmies>(Decide(Arrange(state, ("venezuela", me, 4)), me)).TerritoryId);
        Assert.True(GameRules.Apply(TestGame.Map, state, me, place).IsSuccess);

        // Kleines Restkontingent: alles auf einmal
        Assert.Equal(2, Assert.IsType<PlaceArmies>(Decide(state with { PlacementQuota = 2 }, me)).Count);
    }

    [Fact]
    public void Reinforce_TradesFirstWhenHoldingFiveCardsAndAlsoInForcedTrade()
    {
        var (state, me) = InPhase(GamePhase.Reinforce);
        var cards = TestGame.Map.Territories.Select(t => t.Id).Take(5).ToArray();
        state = state with
        {
            PlacementQuota = 3,
            Hands = state.Hands.SetItem(me, [.. cards]),
            DrawPile = [.. state.DrawPile.Where(c => !cards.Contains(c))],
        };
        state = state with { Players = state.Players.SetItem(me, state.Players[me] with { ArmiesToPlace = 3 }) };

        var trade = Assert.IsType<TradeCards>(Decide(state, me));
        Assert.True(GameRules.Apply(TestGame.Map, state, me, trade).IsSuccess);

        // Pflichttausch mit Quote 0: ebenfalls zuerst tauschen
        var forced = state with { Phase = GamePhase.ForcedTrade, PlacementQuota = 0, Players = state.Players.SetItem(me, state.Players[me] with { ArmiesToPlace = 0 }) };
        Assert.IsType<TradeCards>(Decide(forced, me));
    }

    [Fact]
    public void MissionFocus_PrefersTargetsInMissionContinents()
    {
        // Brasilien (5) grenzt an Argentinien, Peru, Venezuela (Südamerika) und Nordafrika (Afrika), alle fremd mit 3.
        // Ohne Mission sind alle vier gleichwertig; mit Mission 4 (Asien und Afrika) wählt die KI Nordafrika (E-19).
        var (state, me) = InPhase(GamePhase.Attack);
        var other = 1 - me;
        state = Arrange(state, [.. state.Territories.Keys.Select(id => (id, other, 3))]);
        // Ägypten (1, nicht angriffsfähig) gehört uns, damit kein fremder Kontinentbonus in Afrika zu brechen ist
        state = Arrange(state, ("brazil", me, 5), ("egypt", me, 1));

        var withMission = state with { Missions = [new MissionAssignment(4, false), new MissionAssignment(4, false)] };
        for (ulong seed = 1; seed <= 10; seed++)
        {
            var attack = Assert.IsType<Attack>(new SimpleAi(seed).NextAction(TestGame.Map, ViewFactory.Create(Guid.Empty, TestGame.Map, withMission, ["A", "B"], me)));
            Assert.Equal(("brazil", "north-africa"), (attack.From, attack.To));
        }

        // Ohne Mission entscheidet der Zufall der KI zwischen den gleichwertigen Zielen
        var targets = Enumerable.Range(1, 20)
            .Select(seed => ((Attack)new SimpleAi((ulong)seed).NextAction(TestGame.Map, ViewFactory.Create(Guid.Empty, TestGame.Map, state, ["A", "B"], me))).To)
            .ToHashSet();
        Assert.True(targets.Count > 1);
    }

    [Fact]
    public void RefusesForeignOrSpectatorViews()
    {
        var (state, me) = InPhase(GamePhase.Attack);
        var ai = new SimpleAi(1);

        Assert.Throws<InvalidOperationException>(() => ai.NextAction(TestGame.Map, ViewFactory.Create(Guid.Empty, TestGame.Map, state, ["A", "B"], 1 - me)));
        Assert.Throws<InvalidOperationException>(() => ai.NextAction(TestGame.Map, ViewFactory.Create(Guid.Empty, TestGame.Map, state, ["A", "B"], viewer: null)));
    }
}
