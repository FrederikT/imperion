using System.Text.Json;
using Conquer.Application.Protocol;
using Conquer.Application.Views;
using Conquer.Engine.Events;
using Conquer.Engine.Rules;
using Conquer.Engine.Setup;
using Conquer.Engine.State;

namespace Conquer.Application.Tests;

/// <summary>Missionsmodus in Sicht und Protokoll (Schritt 8.2): GR-S-09 verdeckt, GR-S-10 bei Spielende offen.</summary>
public class MissionViewTests
{
    private static readonly RuleSet Missions = RuleSet.Classic with { Victory = VictoryRule.Missions };

    private static SetupOutcome Setup() =>
        GameSetup.Create(TestGame.Map, [new(SeatKind.Human, 1), new(SeatKind.Human, 2), new(SeatKind.Human, 3)], Missions, 5).Value;

    [Fact]
    public void GR_S09_ViewShowsOnlyTheOwnMissionAndTheRules()
    {
        var state = Setup().State;

        for (var seat = 0; seat < 3; seat++)
        {
            var view = ViewFactory.Create(Guid.Empty, TestGame.Map, state, ["A", "B", "C"], seat);
            Assert.Equal(state.Missions[seat], view.Mission);
            Assert.Equal(MissionRules.Progress(TestGame.Map, state, seat).ToArray(), view.MissionProgress.ToArray()); // F-68
            Assert.NotEmpty(view.MissionProgress);
            Assert.Empty(view.RevealedMissions);
            Assert.Equal(VictoryRule.Missions, view.Rules.Victory);

            // Keine fremde Missions-ID im JSON der Sicht
            var json = JsonSerializer.Serialize(view, GameJson.Options);
            foreach (var other in state.Missions.Where((_, i) => i != seat).Select(m => m.MissionId).Where(id => id != state.Missions[seat].MissionId))
            {
                Assert.DoesNotContain($"\"missionId\":{other}", json, StringComparison.Ordinal);
            }
        }

        var spectator = ViewFactory.Create(Guid.Empty, TestGame.Map, state, ["A", "B", "C"], viewer: null);
        Assert.Null(spectator.Mission);
        Assert.Empty(spectator.MissionProgress);
    }

    [Fact]
    public void GR_S10_AllMissionsAreRevealedAtGameOver()
    {
        var state = Setup().State with { Phase = GamePhase.GameOver, Winner = 1 };

        var view = ViewFactory.Create(Guid.Empty, TestGame.Map, state, ["A", "B", "C"], viewer: null);

        Assert.Equal(state.Missions.ToArray(), view.RevealedMissions.ToArray());
    }

    [Fact]
    public void ViewWithoutMissionModeHasNoMission()
    {
        var state = GameSetup.Create(TestGame.Map, [new(SeatKind.Human, 1), new(SeatKind.Human, 2)], RuleSet.Classic, 5).Value.State;

        var view = ViewFactory.Create(Guid.Empty, TestGame.Map, state, ["A", "B"], 0);

        Assert.Null(view.Mission);
        Assert.Empty(view.MissionProgress);
        Assert.Empty(view.RevealedMissions);
        Assert.Equal(VictoryRule.WorldDomination, view.Rules.Victory);
    }

    [Fact]
    public void GR_S09_MissionEventsReachOnlyTheirSeat()
    {
        var events = Setup().Events;

        for (var seat = 0; seat < 3; seat++)
        {
            var mine = ViewFactory.EventsFor(events, seat).OfType<MissionAssigned>().ToList();
            Assert.Equal(seat, Assert.Single(mine).PlayerId);
        }

        Assert.Empty(ViewFactory.EventsFor(events, viewer: null).OfType<MissionAssigned>());
        Assert.Empty(ViewFactory.EventsFor([new MissionChanged(1, 10, true)], 0));
        Assert.Single(ViewFactory.EventsFor([new MissionChanged(1, 10, true)], 1));
    }

    [Fact]
    public void Events_MissionEventsAreSerializable()
    {
        var json = JsonSerializer.Serialize<GameEvent>(new MissionsRevealed([new(10, false), new(8, true)]), GameJson.Options);

        Assert.Contains("\"type\":\"missionsRevealed\"", json, StringComparison.Ordinal);
        Assert.Contains("\"fallback\":true", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Snapshot_RoundTripKeepsMissions()
    {
        var state = Setup().State;

        var restored = GameJson.DeserializeSnapshot(GameJson.SerializeSnapshot(state));

        Assert.Equal(state.Missions.ToArray(), restored.Missions.ToArray());
        Assert.True(state.ContentEquals(restored));
    }

    [Fact]
    public void Snapshot_WithoutMissionsFieldLoadsAsEmpty()
    {
        // Snapshots aus M1 haben kein Feld „missions“; sie bleiben lesbar.
        var state = GameSetup.Create(TestGame.Map, [new(SeatKind.Human, 1), new(SeatKind.Human, 2)], RuleSet.Classic, 5).Value.State;
        var json = GameJson.SerializeSnapshot(state);
        var withoutField = json.Replace(",\"missions\":[]", "", StringComparison.Ordinal);
        Assert.NotEqual(json, withoutField);

        var restored = GameJson.DeserializeSnapshot(withoutField);

        Assert.True(restored.Missions.IsEmpty);
        Assert.True(state.ContentEquals(restored));
    }
}
