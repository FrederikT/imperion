using System.Text.Json;
using Conquer.Application.Protocol;
using Conquer.Application.Views;
using Conquer.Engine.Actions;
using Conquer.Engine.Events;
using Conquer.Engine.Setup;
using Conquer.Engine.State;

namespace Conquer.Application.Tests;

/// <summary>JSON-Format für Aktionen, Ereignisse und Snapshots.</summary>
public class ProtocolTests
{
    private static GameAction? Parse(string json, out string? error)
    {
        using var doc = JsonDocument.Parse(json);
        return GameJson.ParseAction(doc.RootElement, out error);
    }

    [Theory]
    [InlineData("""{"type":"placeArmies","territoryId":"alaska","count":3}""", typeof(PlaceArmies))]
    [InlineData("""{"type":"attack","from":"alaska","to":"kamchatka","dice":3}""", typeof(Attack))]
    [InlineData("""{"type":"occupy","armies":2}""", typeof(Occupy))]
    [InlineData("""{"type":"chooseDefense","dice":1}""", typeof(ChooseDefense))]
    [InlineData("""{"type":"endAttack"}""", typeof(EndAttack))]
    [InlineData("""{"type":"fortify","from":"alaska","to":"alberta","armies":1}""", typeof(Fortify))]
    [InlineData("""{"type":"endTurn"}""", typeof(EndTurn))]
    [InlineData("""{"type":"tradeCards","card1":"a","card2":"b","card3":"c"}""", typeof(TradeCards))]
    [InlineData("""{"count":3,"type":"placeArmies","territoryId":"alaska"}""", typeof(PlaceArmies))] // Typ nicht zuerst
    public void Actions_AreParsedByTypeDiscriminator(string json, Type expected)
    {
        var action = Parse(json, out var error);

        Assert.Null(error);
        Assert.IsType(expected, action);
    }

    [Fact]
    public void Actions_ValuesAreBound()
    {
        Assert.Equal(new Attack("alaska", "kamchatka", 3), Parse("""{"type":"attack","from":"alaska","to":"kamchatka","dice":3}""", out _));
        Assert.Equal(new TradeCards("a", "b", "c", "a"), Parse("""{"type":"tradeCards","card1":"a","card2":"b","card3":"c","bonusTerritory":"a"}""", out _));
    }

    [Theory]
    [InlineData("""{"type":"attack","from":"alaska","to":"kamchatka","dice":3,"defenderDice":1}""")] // ADR-0005
    [InlineData("""{"type":"teleport","to":"alaska"}""")]
    [InlineData("""{"territoryId":"alaska","count":3}""")]
    [InlineData("""{"type":"placeArmies","territoryId":"alaska","count":"drei"}""")]
    [InlineData("""{"type":"endTurn","extra":true}""")]
    public void Actions_WithUnknownTypeOrFieldsAreRejected(string json)
    {
        Assert.Null(Parse(json, out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void Actions_AllEngineActionTypesAreKnown()
    {
        Assert.Equal(["attack", "chooseDefense", "endAttack", "endTurn", "fortify", "occupy", "placeArmies", "resumeAttack", "tradeCards", "voteResume"], GameJson.ActionTypes.ToArray());
    }

    [Fact]
    public void Events_AreSerializedWithTypeDiscriminator()
    {
        GameEvent e = new DiceRolled(0, 1, "alaska", "kamchatka", [6, 5], [4], 0, 1);

        var json = JsonSerializer.Serialize(e, GameJson.Options);

        Assert.Contains("\"type\":\"diceRolled\"", json, StringComparison.Ordinal);
        Assert.Contains("\"attackerDice\":[6,5]", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Events_RedactedVariantsAreSerializable()
    {
        GameEvent e = new CardDrawnRedacted(2);

        Assert.Contains("\"type\":\"cardDrawnRedacted\"", JsonSerializer.Serialize(e, GameJson.Options), StringComparison.Ordinal);
    }

    [Fact]
    public void Snapshot_RoundTripIsLossless()
    {
        var state = TestGame.Advance(GameSetup.Create(TestGame.Map, [new(SeatKind.Human, 1), new(SeatKind.Ai, 2), new(SeatKind.Human, 3)],
            Engine.Rules.RuleSet.Classic, 7).Value.State, 120);

        var restored = GameJson.DeserializeSnapshot(GameJson.SerializeSnapshot(state));

        Assert.Equal(state.ToCanonicalString(), restored.ToCanonicalString());
        Assert.Same(StringComparer.Ordinal, restored.Territories.KeyComparer);
    }

    [Fact]
    public void Snapshot_RoundTripKeepsHandsPilesOccupationAndWinner()
    {
        var state = GameSetup.Create(TestGame.Map, [new(SeatKind.Human, 1), new(SeatKind.Ai, 2)], Engine.Rules.RuleSet.Classic, 11).Value.State;
        state = state with
        {
            Hands = [["alaska", "brazil"], ["china"]],
            DrawPile = [.. state.DrawPile.Where(c => c is not "alaska" and not "brazil" and not "china" and not "peru")],
            DiscardPile = ["peru"],
            TradeCount = 3,
            TradeBonusUsedThisTurn = true,
            ConqueredThisTurn = true,
            Occupation = new PendingOccupation("alaska", "kamchatka", 2, 5),
            Winner = 1,
            Phase = GamePhase.GameOver,
            Players = state.Players.SetItem(0, state.Players[0] with { Eliminated = true }),
        };

        var restored = GameJson.DeserializeSnapshot(GameJson.SerializeSnapshot(state));

        Assert.Equal(state.ToCanonicalString(), restored.ToCanonicalString());
    }

    [Theory]
    [InlineData("""{"schema":2,"state":null}""")]
    [InlineData("""{"schema":1}""")]
    [InlineData("""{"schema":1,"state":null,"extra":1}""")]
    public void Snapshot_SchemaMismatchOrUnknownFieldsFail(string json)
    {
        Assert.Throws<JsonException>(() => GameJson.DeserializeSnapshot(json));
    }

    [Fact]
    public void Snapshot_UnknownStateFieldFails()
    {
        var json = GameJson.SerializeSnapshot(TestGame.Advance(GameSetup.Create(TestGame.Map, [new(SeatKind.Human, 1), new(SeatKind.Human, 2)],
            Engine.Rules.RuleSet.Classic, 1).Value.State, 1));
        var tampered = json.Replace("\"version\":", "\"unbekannt\":1,\"version\":", StringComparison.Ordinal);

        Assert.Throws<JsonException>(() => GameJson.DeserializeSnapshot(tampered));
    }

    [Theory]
    [InlineData("""{"type":"forceEndTurn"}""")]
    [InlineData("""{"type":"pauseGame","until":"2026-12-01T14:30:00Z","requestedBy":0}""")]
    [InlineData("""{"type":"resumeGame","now":"2026-12-01T14:30:00Z"}""")]
    [InlineData("""{"type":"systemAction"}""")]
    public void Actions_SystemActionsCannotBeSentByClients(string json)
    {
        // ADR-0007: Systemaktionen sind keine GameAction und daher nicht im Protokoll registriert
        Assert.Null(Parse(json, out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void Snapshot_KeepsStallCounterAndResignation()
    {
        var state = GameSetup.Create(TestGame.Map, [new(SeatKind.Human, 1), new(SeatKind.Ai, 2)], Engine.Rules.RuleSet.Classic, 9).Value.State;
        state = state with { Players = state.Players.SetItem(1, state.Players[1] with { StalledTurns = 3, Resigned = true }) };

        var restored = GameJson.DeserializeSnapshot(GameJson.SerializeSnapshot(state));

        Assert.Equal((3, true), (restored.Players[1].StalledTurns, restored.Players[1].Resigned));
    }

    [Fact]
    public void Snapshot_KeepsThePauseAndTheViewShowsIt()
    {
        var state = GameSetup.Create(TestGame.Map, [new(SeatKind.Human, 1), new(SeatKind.Human, 2)], Engine.Rules.RuleSet.Classic, 9).Value.State;
        // Nicht-UTC-Versatz: derselbe Zeitpunkt muss nach dem Laden gleich sein (Review #71)
        var until = new DateTimeOffset(2026, 12, 1, 15, 30, 0, TimeSpan.FromHours(1));
        state = state with { Pause = new PauseState(until, 1, [0]) };

        var restored = GameJson.DeserializeSnapshot(GameJson.SerializeSnapshot(state));
        var view = ViewFactory.Create(Guid.NewGuid(), TestGame.Map, restored, ["A", "B"], 0);

        Assert.Equal((until, 1), (restored.Pause!.Until, restored.Pause.RequestedBy));
        Assert.Equal([0], restored.Pause.ResumeVotes.ToArray());
        Assert.Equal(until, view.Pause!.Until);
    }

    [Theory]
    [InlineData("[1,2]")]
    [InlineData("null")]
    [InlineData("\"endTurn\"")]
    public void Actions_NonObjectJsonIsRejected(string json)
    {
        Assert.Null(Parse(json, out var error));
        Assert.NotNull(error);
        Assert.Null(GameJson.ParseAction(default, out _));
    }

    [Fact]
    public void Snapshot_RestoredStateContinuesIdentically()
    {
        var state = TestGame.Advance(GameSetup.Create(TestGame.Map, [new(SeatKind.Human, 1), new(SeatKind.Human, 2)],
            Engine.Rules.RuleSet.Classic, 9).Value.State, 50);
        var restored = GameJson.DeserializeSnapshot(GameJson.SerializeSnapshot(state));

        Assert.Equal(TestGame.Advance(state, 60).ToCanonicalString(), TestGame.Advance(restored, 60).ToCanonicalString());
    }
}
