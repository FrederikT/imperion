using System.Collections.Immutable;
using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.Rules;
using Conquer.Engine.Setup;
using Conquer.Engine.State;
using static Conquer.Engine.Tests.Scenario;

namespace Conquer.Engine.Tests.Rules;

/// <summary>
/// Missionsmodus (Schritt 8.2): GR-S-03 … GR-S-06, GR-S-08 … GR-S-10, E-11, E-15.
/// Sitze aus <see cref="Scenario.Seats"/>: Spieler 0 gelb (1), Spieler 1 rot (2), Spieler 2 grün (3), …
/// Missionen der Klassik-Karte: 1–3 zwei Kontinente + beliebiger, 4–7 zwei Kontinente, 8 = 24 Länder,
/// 9 = 18 Länder mit je 2, 10 rot, 11 gelb, 12 blau, 13 rosa, 14 schwarz, 15 grün vernichten.
/// </summary>
public sealed class MissionTests
{
    private static readonly RuleSet Missions = RuleSet.Classic with { Victory = VictoryRule.Missions };

    private static GameState MissionGame(int players = 3, ulong seed = 42) => NewGame(players, seed, Missions);

    /// <summary>Partie im ersten Zug (Verstärken) mit festgelegten Missionen; Zugreihenfolge 0, 1, 2, …, Spieler 0 ist am Zug.</summary>
    private static GameState InFirstTurn(params MissionAssignment[] missions)
    {
        var state = CompleteInitialPlacement(MissionGame(missions.Length));
        Assert.Equal(GamePhase.Reinforce, state.Phase);
        var quota = state.PlacementQuota;
        return state with
        {
            Missions = [.. missions],
            TurnOrder = [.. Enumerable.Range(0, missions.Length)],
            TurnIndex = 0,
            Players = [.. state.Players.Select(p => p with { ArmiesToPlace = p.Id == 0 ? quota : 0 })],
        };
    }

    private static MissionAssignment M(int id, bool fallback = false) => new(id, fallback);

    /// <summary>Gibt dem Spieler genau <paramref name="count"/> Länder (ordinal) mit je <paramref name="armies"/> Einheiten, den Rest anderen.</summary>
    private static GameState WithTerritories(GameState state, int player, int count, int armies, int other)
    {
        var ids = state.Territories.Keys.ToList();
        return Arrange(state, [.. ids.Select((id, i) => (id, i < count ? player : other, i < count ? armies : 1))]);
    }

    // ---------------------------------------------------------------- Vergabe (GR-S-08)

    [Theory]
    [InlineData(2, 1UL)]
    [InlineData(3, 2UL)]
    [InlineData(6, 3UL)]
    public void GR_S08_EverySeatGetsADifferentMissionFromTheMap(int players, ulong seed)
    {
        var setup = GameSetup.Create(Map, Seats(players), Missions, seed).Value;
        var missions = setup.State.Missions;

        Assert.Equal(players, missions.Length);
        Assert.Equal(players, missions.Select(m => m.MissionId).Distinct().Count());
        Assert.All(missions, m => Assert.Contains(Map.Missions, x => x.Id == m.MissionId));
        // Jede Zuteilung als privates Ereignis an genau diesen Sitz
        var assigned = setup.Events.OfType<MissionAssigned>().ToList();
        Assert.Equal(Enumerable.Range(0, players), assigned.Select(e => e.Recipient));
        Assert.Equal(missions.Select(m => m.MissionId), assigned.Select(e => e.MissionId));
    }

    [Fact]
    public void E16_MissionNineIsNotAssignedInTwoPlayerGames()
    {
        var twoPlayer = Enumerable.Range(1, 300).SelectMany(s => MissionGame(2, (ulong)s).Missions).Select(m => m.MissionId).ToHashSet();
        var threePlayer = Enumerable.Range(1, 300).SelectMany(s => MissionGame(3, (ulong)s).Missions).Select(m => m.MissionId).ToHashSet();

        Assert.DoesNotContain(9, twoPlayer);
        Assert.Equal(14, twoPlayer.Count); // alle übrigen kommen vor
        Assert.Contains(9, threePlayer);
        Assert.False(MissionRules.IsAvailable(Map.Missions.Single(m => m.Id == 9), 2));
        Assert.True(MissionRules.IsAvailable(Map.Missions.Single(m => m.Id == 9), 3));
        Assert.True(MissionRules.IsAvailable(Map.Missions.Single(m => m.Id == 8), 2));
    }

    [Fact]
    public void GR_S08_AssignmentIsDeterministicAndKeepsTheBoardOfTheSeed()
    {
        var a = MissionGame(4, 7);
        var b = MissionGame(4, 7);
        var classic = NewGame(4, 7);

        Assert.Equal(a.ToCanonicalString(), b.ToCanonicalString());
        // Missionen werden nach Verteilung und Stapel gezogen: Brett, Reihenfolge und Stapel bleiben gleich
        Assert.Equal(classic.Territories, a.Territories);
        Assert.Equal(classic.TurnOrder.ToArray(), a.TurnOrder.ToArray());
        Assert.Equal(classic.DrawPile.ToArray(), a.DrawPile.ToArray());
        Assert.Contains("missions=", a.ToCanonicalString(), StringComparison.Ordinal);
        Assert.DoesNotContain("missions=", classic.ToCanonicalString(), StringComparison.Ordinal);
        Assert.True(classic.Missions.IsEmpty);
    }

    [Fact]
    public void GR_S08_MissionsVaryWithTheSeed()
    {
        var distinct = Enumerable.Range(1, 20).Select(s => string.Join(',', MissionGame(3, (ulong)s).Missions.Select(m => m.MissionId))).Distinct().Count();
        Assert.True(distinct > 10, $"nur {distinct} verschiedene Zuteilungen");
    }

    [Fact]
    public void GR_S05_FallbackFromTheStartForAbsentOrOwnColor()
    {
        // 3 Spieler: Farben gelb, rot, grün. Mission 12 (blau) fehlt im Spiel, Mission 11 (gelb) ist für Spieler 0 die eigene.
        var rng = Enumerable.Range(1, 400).Select(s => MissionGame(3, (ulong)s)).SelectMany(g => g.Missions.Select((m, seat) => (m, seat))).ToList();

        Assert.All(rng.Where(x => x.m.MissionId is 12 or 13 or 14), x => Assert.True(x.m.Fallback));
        Assert.All(rng.Where(x => x.m.MissionId is >= 1 and <= 9), x => Assert.False(x.m.Fallback));
        Assert.All(rng.Where(x => (x.m.MissionId, x.seat) is (11, 0) or (10, 1) or (15, 2)), x => Assert.True(x.m.Fallback));
        Assert.All(rng.Where(x => x.m.MissionId is 10 or 11 or 15 && (x.m.MissionId, x.seat) is not ((11, 0) or (10, 1) or (15, 2))),
            x => Assert.False(x.m.Fallback));
    }

    [Fact]
    public void MissionModeIsSupportedForUpToSixPlayers()
    {
        Assert.Empty(Missions.Unsupported());
        Assert.True(GameSetup.Create(Map, Seats(6), Missions, 1).IsSuccess);
    }

    // ---------------------------------------------------------------- Erfüllung (GR-S-04 … GR-S-06)

    [Fact]
    public void GR_S04_ContinentsPlusAnyOtherContinent()
    {
        // Mission 1: Europa und Australien plus ein beliebiger weiterer Kontinent
        var state = InFirstTurn(M(1), M(4), M(5));
        state = WithOwner(state, 1, state.Territories.Keys);
        state = WithOwner(state, 0, Continent("europe").Concat(Continent("australia")));
        Assert.False(MissionRules.IsFulfilled(Map, state, 0));

        state = WithOwner(state, 0, Continent("south-america"));
        Assert.True(MissionRules.IsFulfilled(Map, state, 0));
    }

    [Fact]
    public void GR_S04_TwoContinentsWithoutExtra()
    {
        // Mission 4: Asien und Afrika
        var state = InFirstTurn(M(4), M(1), M(5));
        state = WithOwner(state, 1, state.Territories.Keys);
        state = WithOwner(state, 0, Continent("asia"));
        Assert.False(MissionRules.IsFulfilled(Map, state, 0));

        state = WithOwner(state, 0, Continent("africa"));
        Assert.True(MissionRules.IsFulfilled(Map, state, 0));
    }

    [Fact]
    public void GR_S06_EighteenTerritoriesWithTwoArmiesEach()
    {
        var state = InFirstTurn(M(9), M(1), M(5));
        Assert.False(MissionRules.IsFulfilled(Map, WithTerritories(state, 0, 18, 1, 1), 0));
        Assert.False(MissionRules.IsFulfilled(Map, WithTerritories(state, 0, 17, 2, 1), 0));
        Assert.True(MissionRules.IsFulfilled(Map, WithTerritories(state, 0, 18, 2, 1), 0));
    }

    [Fact]
    public void TwentyFourTerritories()
    {
        var state = InFirstTurn(M(8), M(1), M(5));
        Assert.False(MissionRules.IsFulfilled(Map, WithTerritories(state, 0, 23, 1, 1), 0));
        Assert.True(MissionRules.IsFulfilled(Map, WithTerritories(state, 0, 24, 1, 1), 0));
    }

    [Fact]
    public void GR_S05_FallbackMissionCountsTwentyFourTerritories()
    {
        var state = InFirstTurn(M(12, fallback: true), M(1), M(5));
        Assert.False(MissionRules.IsFulfilled(Map, WithTerritories(state, 0, 23, 1, 1), 0));
        Assert.True(MissionRules.IsFulfilled(Map, WithTerritories(state, 0, 24, 1, 1), 0));
    }

    // ---------------------------------------------------------------- Fortschritt (F-68)

    [Fact]
    public void F68_ProgressListsContinentsAndTheBestOtherContinent()
    {
        // Mission 1: Europa und Australien plus ein beliebiger weiterer Kontinent
        var state = InFirstTurn(M(1), M(4), M(5));
        state = WithOwner(state, 1, state.Territories.Keys);
        state = WithOwner(state, 0, Continent("europe").Concat(Continent("australia").Take(2)).Concat(Continent("south-america").Take(3)));

        var progress = MissionRules.Progress(Map, state, 0);

        Assert.Equal(
            [
                new MissionGoal(MissionGoalKind.Continent, "europe", 7, 7),
                new MissionGoal(MissionGoalKind.Continent, "australia", 2, 4),
                new MissionGoal(MissionGoalKind.AnyContinent, "south-america", 3, 4),
            ],
            progress.ToArray());
        Assert.False(MissionRules.IsFulfilled(Map, state, 0));

        state = WithOwner(state, 0, Continent("australia").Concat(Continent("south-america")));
        Assert.All(MissionRules.Progress(Map, state, 0), g => Assert.Equal(g.Need, g.Have));
        Assert.True(MissionRules.IsFulfilled(Map, state, 0));
    }

    [Fact]
    public void F68_ProgressCountsTerritoriesWithEnoughArmiesAndRemainingTargetTerritories()
    {
        var territories = InFirstTurn(M(9), M(1), M(5));
        Assert.Equal([new MissionGoal(MissionGoalKind.Territories, null, 17, 18)],
            MissionRules.Progress(Map, WithTerritories(territories, 0, 17, 2, 1), 0).ToArray());

        // Mission 10: Rot (Spieler 1) besiegen; Ziel 0 verbleibende Länder
        var eliminate = WithTerritories(InFirstTurn(M(10), M(1), M(5)), 0, 30, 1, 1);
        Assert.Equal([new MissionGoal(MissionGoalKind.Eliminate, null, eliminate.TerritoryCount(1), 0)],
            MissionRules.Progress(Map, eliminate, 0).ToArray());

        // Ersatzauftrag zählt Länder (GR-S-05)
        var fallback = WithTerritories(InFirstTurn(M(12, fallback: true), M(1), M(5)), 0, 20, 1, 1);
        Assert.Equal([new MissionGoal(MissionGoalKind.Territories, null, 20, 24)], MissionRules.Progress(Map, fallback, 0).ToArray());
        Assert.Empty(MissionRules.Progress(Map, NewGame(3, 42, RuleSet.Classic), 0));
        var resigned = fallback with { Players = fallback.Players.SetItem(0, fallback.Players[0] with { Resigned = true }) };
        Assert.Empty(MissionRules.Progress(Map, resigned, 0)); // GR-S-12
    }

    // ---------------------------------------------------------------- Sieg im Spielablauf (GR-S-03, GR-S-08 … GR-S-10)

    [Fact]
    public void GR_S03_EliminatingTheTargetColorWinsAndRevealsAllMissions()
    {
        // Spieler 0 hat Mission 10 (rot = Spieler 1). Rot besitzt nur noch Alaska mit 1 Einheit.
        var state = InFirstTurn(M(10), M(4), M(5)) with { Phase = GamePhase.Attack, PlacementQuota = 0 };
        state = state with { Players = [.. state.Players.Select(p => p with { ArmiesToPlace = 0 })] };
        state = WithOwner(state, 2, state.Territories.Keys);
        state = Arrange(state, ("alaska", 1, 1), ("kamchatka", 0, 5));
        Assert.Equal(0, state.CurrentPlayer);

        var outcome = ApplyWithDice(state, 0, new Attack("kamchatka", "alaska", 3), 6, 6, 6, 1);

        Assert.Equal(GamePhase.GameOver, outcome.State.Phase);
        Assert.Equal(0, outcome.State.Winner);
        Assert.Contains(outcome.Events, e => e is PlayerEliminated { PlayerId: 1, EliminatedBy: 0 });
        var revealed = Assert.Single(outcome.Events.OfType<MissionsRevealed>());
        Assert.Equal([10, 4, 5], revealed.Missions.Select(m => m.MissionId));
        Assert.IsType<MissionsRevealed>(outcome.Events[^1]);
    }

    [Fact]
    public void GR_S05_TargetEliminatedByAnotherSwitchesToFallback()
    {
        // Spieler 2 hat Mission 10 (rot = Spieler 1); Spieler 0 eliminiert Rot. Spieler 2 besitzt nur Australien (4 Länder),
        // Spieler 0 den Rest; Mission 6 (Nordamerika + Australien) von Spieler 0 ist damit nicht erfüllt.
        var state = InFirstTurn(M(6), M(1), M(10)) with { Phase = GamePhase.Attack, PlacementQuota = 0 };
        state = state with { Players = [.. state.Players.Select(p => p with { ArmiesToPlace = 0 })] };
        state = WithOwner(state, 0, state.Territories.Keys);
        state = WithOwner(state, 2, Continent("australia"));
        state = Arrange(state, ("alaska", 1, 1), ("kamchatka", 0, 5));

        var outcome = ApplyWithDice(state, 0, new Attack("kamchatka", "alaska", 3), 6, 6, 6, 1);

        Assert.NotEqual(GamePhase.GameOver, outcome.State.Phase);
        Assert.Equal(M(10, fallback: true), outcome.State.Missions[2]);
        var changed = Assert.Single(outcome.Events.OfType<MissionChanged>());
        Assert.Equal(2, changed.Recipient);
        Assert.False(MissionRules.IsFulfilled(Map, outcome.State, 2)); // Ersatzauftrag: 24 Länder, nicht die Eliminierung
    }

    [Fact]
    public void GR_S08_PlacingArmiesCanFulfilTheMissionOfTheActor()
    {
        // Mission 9: 18 Länder mit je 2. Spieler 0 hat 18 Länder, eines davon mit 1 Einheit.
        var state = InFirstTurn(M(9), M(1), M(5));
        state = WithTerritories(state, 0, 18, 2, 1);
        var weak = state.Territories.Keys.First();
        state = Arrange(state, (weak, 0, 1));
        Assert.Equal(GamePhase.Reinforce, state.Phase);

        var outcome = Apply(state, 0, new PlaceArmies(weak, 1));

        Assert.Equal(GamePhase.GameOver, outcome.State.Phase);
        Assert.Equal(0, outcome.State.Winner);
        Assert.Equal(0, outcome.State.PlacementQuota);
        Assert.All(outcome.State.Players, p => Assert.Equal(0, p.ArmiesToPlace));
        Assert.Single(outcome.Events.OfType<GameWon>());
        Assert.Single(outcome.Events.OfType<MissionsRevealed>());

        // Keine weitere Aktion möglich
        Assert.Equal(ActionErrors.GameOver, GameRules.Apply(Map, outcome.State, 0, new EndAttack()).Error!.Code);
    }

    [Fact]
    public void GR_S08_MissionFulfilledOutsideOwnTurnWinsAtTurnStart()
    {
        // Spieler 1 hat bereits 24 Länder (Ersatzauftrag), Spieler 0 beendet seinen Zug → Spieler 1 gewinnt bei Zugbeginn.
        var state = InFirstTurn(M(4), M(12, fallback: true), M(5));
        state = WithTerritories(state, 1, 24, 1, 0);
        state = state with { Phase = GamePhase.Fortify, PlacementQuota = 0, Players = [.. state.Players.Select(p => p with { ArmiesToPlace = 0 })] };
        Assert.Equal(0, state.CurrentPlayer);
        var next = state.TurnOrder[1];
        Assert.Equal(1, next);

        var outcome = Apply(state, 0, new EndTurn());

        Assert.Equal(GamePhase.GameOver, outcome.State.Phase);
        Assert.Equal(1, outcome.State.Winner);
        Assert.Contains(outcome.Events, e => e is TurnStarted { PlayerId: 1 });
        Assert.All(outcome.State.Players, p => Assert.Equal(0, p.ArmiesToPlace));
    }

    [Theory]
    [InlineData(5UL)]
    [InlineData(9UL)]
    public void GR_S08_LastPlacementNeverWinsForThePlacerOnlyTheFirstPlayerAtTurnStart(ulong seed)
    {
        // 2 Spieler mit 21 Ländern: Mission 9 (18 × 2) ist nach der Setzrunde für beide erreichbar. Weder während der
        // Setzrunde noch mit der letzten Setzaktion gewinnt der Setzer; geprüft wird bei Zugbeginn nur der aktive Spieler.
        // Review #27: Bei den Seeds 5 und 9 setzt Spieler 0 zuletzt, während Spieler 1 den ersten Zug hat.
        var state = MissionGame(2, seed) with { Missions = [M(9), M(9)] };
        int lastPlacer = -1;
        while (state.Phase == GamePhase.InitialPlacement)
        {
            var p = state.CurrentPlayer;
            lastPlacer = p;
            var target = state.Territories.Where(kv => kv.Value.Owner == p).OrderBy(kv => kv.Value.Armies).ThenBy(kv => kv.Key, StringComparer.Ordinal).First().Key;
            var outcome = Apply(state, p, new PlaceArmies(target, state.PlacementQuota));
            if (outcome.State.Turn == 0)
            {
                Assert.DoesNotContain(outcome.Events, e => e is GameWon);
            }

            state = outcome.State;
        }

        var first = state.TurnOrder[0];
        Assert.NotEqual(first, lastPlacer);
        Assert.True(MissionRules.IsFulfilled(Map, state with { Phase = GamePhase.Reinforce }, lastPlacer));
        // Sieger ist, falls überhaupt, der Spieler mit dem ersten Zug – nie der letzte Setzer
        Assert.Equal(GamePhase.GameOver, state.Phase);
        Assert.Equal(first, state.Winner);
        Assert.Equal(first, state.CurrentPlayer);
    }

    [Fact]
    public void GR_S05_EliminatedOwnersKeepTheirMissionUnchanged()
    {
        // Spieler 2 (Mission 10, rot) ist bereits ausgeschieden; Spieler 0 eliminiert Rot: keine Umstellung für Spieler 2.
        var state = InFirstTurn(M(6), M(1), M(10)) with { Phase = GamePhase.Attack, PlacementQuota = 0 };
        state = state with { Players = [.. state.Players.Select(p => p with { ArmiesToPlace = 0, Eliminated = p.Id == 2 })] };
        state = WithOwner(state, 0, state.Territories.Keys);
        state = Arrange(state, ("alaska", 1, 1), ("kamchatka", 0, 5));
        state = WithOwner(state, 1, ["egypt"]); // Rot hat zwei Länder; Mission 4 (Asien + Afrika) von Spieler 0 ohne Ägypten unerfüllt
        state = state with { Missions = [M(4), M(1), M(10)] };

        var outcome = ApplyWithDice(state, 0, new Attack("kamchatka", "alaska", 3), 6, 6, 6, 1);

        Assert.DoesNotContain(outcome.Events, e => e is PlayerEliminated); // Rot hat noch Ägypten
        state = Arrange(outcome.State with { Phase = GamePhase.Attack, Occupation = null }, ("egypt", 1, 1), ("north-africa", 0, 5));
        outcome = ApplyWithDice(state, 0, new Attack("north-africa", "egypt", 3), 6, 6, 6, 1);

        Assert.Contains(outcome.Events, e => e is PlayerEliminated { PlayerId: 1 });
        Assert.Equal(M(10), outcome.State.Missions[2]);
        Assert.Empty(outcome.Events.OfType<MissionChanged>());
    }

    [Fact]
    public void GR_S05_OwnerWithFallbackDoesNotWinByEliminatingTheColor()
    {
        // Spieler 0 hat Mission 10 bereits als Ersatzauftrag (24 Länder) und eliminiert Rot mit nur wenigen Ländern.
        var state = InFirstTurn(M(10, fallback: true), M(1), M(5)) with { Phase = GamePhase.Attack, PlacementQuota = 0 };
        state = state with { Players = [.. state.Players.Select(p => p with { ArmiesToPlace = 0 })] };
        state = WithOwner(state, 2, state.Territories.Keys);
        state = WithOwner(state, 0, Continent("asia"));
        state = Arrange(state, ("alaska", 1, 1), ("kamchatka", 0, 5));

        var outcome = ApplyWithDice(state, 0, new Attack("kamchatka", "alaska", 3), 6, 6, 6, 1);

        Assert.Contains(outcome.Events, e => e is PlayerEliminated { PlayerId: 1 });
        Assert.NotEqual(GamePhase.GameOver, outcome.State.Phase);
    }

    [Fact]
    public void E11_ConqueringTheLastTerritoryEndsAMissionGame()
    {
        // Weltherrschaft gewinnt auch im Missionsmodus (E-11). Hinweis: Mit allen Ländern ist auf der Klassik-Karte
        // jede Mission ohnehin erfüllt; der Test sichert, dass die Partie sofort endet und genau einmal aufdeckt.
        var state = InFirstTurn(M(4), M(1), M(5)) with { Phase = GamePhase.Attack, PlacementQuota = 0 };
        state = state with { Players = [.. state.Players.Select(p => p with { ArmiesToPlace = 0, Eliminated = p.Id == 2 })] };
        state = WithOwner(state, 0, state.Territories.Keys);
        state = Arrange(state, ("alaska", 1, 1), ("kamchatka", 0, 5));
        state = state with { Missions = [M(6), M(1), M(5)] };

        var outcome = ApplyWithDice(state, 0, new Attack("kamchatka", "alaska", 3), 6, 6, 6, 1);

        Assert.Equal(GamePhase.GameOver, outcome.State.Phase);
        Assert.Equal(0, outcome.State.Winner);
        Assert.Single(outcome.Events.OfType<MissionsRevealed>());
    }

    [Fact]
    public void WorldDominationModeHasNoMissions()
    {
        var setup = GameSetup.Create(Map, Seats(3), RuleSet.Classic, 1).Value;
        Assert.True(setup.State.Missions.IsEmpty);
        Assert.Empty(setup.Events.OfType<MissionAssigned>());
    }

    // ---------------------------------------------------------------- ganze Partien

    [Theory]
    [InlineData(2, 11UL)]
    [InlineData(3, 12UL)]
    [InlineData(4, 13UL)]
    [InlineData(6, 14UL)]
    public void Simulation_MissionGamesEndWithAWinnerAndRevealOnce(int players, ulong seed)
    {
        var state = MissionGame(players, seed);
        var revealed = 0;
        var actions = 0;
        while (state.Phase != GamePhase.GameOver)
        {
            Assert.True(actions++ < 200_000, $"Partie endet nicht (Zug {state.Turn})");
            var outcome = Apply(state, state.CurrentPlayer, SimpleBot.NextAction(state));
            revealed += outcome.Events.OfType<MissionsRevealed>().Count();
            state = outcome.State;
            AssertCardsConserved(state);
        }

        var winner = Assert.IsType<int>(state.Winner);
        Assert.Equal(1, revealed);
        Assert.False(state.Players[winner].Eliminated);
        Assert.True(MissionRules.IsFulfilled(Map, state, winner) || state.Territories.Values.All(t => t.Owner == winner));
    }

    [Fact]
    public void Golden_MissionGameForSeed77IsStable()
    {
        var state = MissionGame(3, 77);
        while (state.Phase != GamePhase.GameOver)
        {
            state = Apply(state, state.CurrentPlayer, SimpleBot.NextAction(state)).State;
        }

        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(state.ToCanonicalString())));
        Assert.Equal(GoldenMission77, $"{state.Winner}@{state.Turn}:{string.Join(',', state.Missions.Select(m => m.MissionId))}:{hash[..16]}");
    }

    // 8.2: erster Golden-Wert einer Missionspartie (Engine + SimpleBot).
    private const string GoldenMission77 = "1@24:6,2,4:166CC52D8F33BFA8";
}
