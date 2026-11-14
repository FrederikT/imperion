using System.Text.Json;
using Conquer.Application.Protocol;
using Conquer.Application.Views;
using Conquer.Engine.Events;
using Conquer.Engine.Setup;
using Conquer.Engine.State;

namespace Conquer.Application.Tests;

/// <summary>ARCHITECTURE §3 / MULTIPLAYER §5: Sichten enthalten nie verdeckte Informationen.</summary>
public class ViewTests
{
    private static GameState StateWithHands()
    {
        var state = GameSetup.Create(TestGame.Map, [new(SeatKind.Human, 1), new(SeatKind.Human, 2), new(SeatKind.Human, 3)],
            Engine.Rules.RuleSet.Classic, 3).Value.State;
        return state with
        {
            Hands = [["alaska", "brazil"], ["china"], []],
            DrawPile = [.. state.DrawPile.Where(c => c is not "alaska" and not "brazil" and not "china")],
        };
    }

    private static string Json(PlayerView view) => JsonSerializer.Serialize(view, GameJson.Options);

    [Fact]
    public void View_ContainsOnlyOwnHandAndCounts()
    {
        var state = StateWithHands();

        var view = ViewFactory.Create(Guid.Empty, TestGame.Map, state, ["A", "B", "C"], viewer: 0);

        Assert.Equal(["alaska", "brazil"], view.Hand.ToArray());
        Assert.Equal([2, 1, 0], view.Players.Select(p => p.Cards));
        Assert.Equal(state.DrawPile.Length, view.DrawPileCount);
        Assert.Equal(4, view.NextTradeValue);
        Assert.Equal(42, view.Territories.Length);
    }

    [Fact]
    public void View_SerializedJsonHasNoHiddenInformation()
    {
        var state = StateWithHands();

        var json = Json(ViewFactory.Create(Guid.Empty, TestGame.Map, state, ["A", "B", "C"], viewer: 0));

        // Fremde Hand: Karten-IDs sind Land-IDs und stehen deshalb in der Länderliste; als Karten erscheinen sie
        // nur im Feld "hand" des Betrachters. Spieler-Einträge enthalten nur Kartenanzahlen.
        using (var doc = JsonDocument.Parse(json))
        {
            Assert.Equal(["alaska", "brazil"], doc.RootElement.GetProperty("hand").EnumerateArray().Select(e => e.GetString()));
            Assert.All(doc.RootElement.GetProperty("players").EnumerateArray(), p =>
                Assert.DoesNotContain(p.EnumerateObject(), prop => prop.Value.ValueKind is JsonValueKind.Array or JsonValueKind.Object));
            Assert.DoesNotContain(doc.RootElement.EnumerateObject(), prop =>
                prop.Name != "hand" && prop.Value.ValueKind == JsonValueKind.Array &&
                prop.Value.EnumerateArray().Any(e => e.ValueKind == JsonValueKind.String));
        }

        Assert.DoesNotContain("random", json, StringComparison.OrdinalIgnoreCase);              // Zufallszustand
        Assert.DoesNotContain("\"drawPile\"", json, StringComparison.Ordinal);                  // Stapelreihenfolge
        Assert.DoesNotContain("\"discardPile\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain(state.Random.S0.ToString(System.Globalization.CultureInfo.InvariantCulture), json, StringComparison.Ordinal);
        Assert.DoesNotContain(string.Join("\",\"", state.DrawPile.Take(3)), json, StringComparison.Ordinal);
    }

    [Fact]
    public void View_InvalidViewerOrNamesAreProgrammingErrors()
    {
        var state = StateWithHands();

        Assert.Throws<ArgumentOutOfRangeException>(() => ViewFactory.Create(Guid.Empty, TestGame.Map, state, ["A", "B", "C"], viewer: 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => ViewFactory.Create(Guid.Empty, TestGame.Map, state, ["A", "B", "C"], viewer: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ViewFactory.Create(Guid.Empty, TestGame.Map, state, ["A", "B"], viewer: 0));
    }

    [Fact]
    public void View_SpectatorSeesNoHand()
    {
        var view = ViewFactory.Create(Guid.Empty, TestGame.Map, StateWithHands(), ["A", "B", "C"], viewer: null);

        Assert.Empty(view.Hand);
        Assert.Null(view.Viewer);
    }

    [Fact]
    public void Events_PrivateEventsAreRedactedForOthers()
    {
        GameEvent[] events =
        [
            new CardDrawn(1, "china"),
            new CardsTransferred(2, 1, ["alaska", "brazil"]),
            new DiceRolled(1, 2, "a", "b", [6], [1], 0, 1),
        ];

        var forOwner = ViewFactory.EventsFor(events, viewer: 1);
        var forOther = ViewFactory.EventsFor(events, viewer: 0);
        var forSpectator = ViewFactory.EventsFor(events, viewer: null);

        Assert.Equal(events, forOwner.ToArray());
        Assert.Equal([new CardDrawnRedacted(1), new CardsTransferredRedacted(2, 1, 2), events[2]], forOther.ToArray());
        Assert.Equal(forOther.ToArray(), forSpectator.ToArray());
        Assert.DoesNotContain("china", JsonSerializer.Serialize(forOther, GameJson.Options), StringComparison.Ordinal);
    }

    [Fact]
    public void View_NextTradeValueIsUnknownForFixedValues()
    {
        // GR-K-03: feste Werte hängen von den Symbolen ab, die Sicht nennt dann keinen einzelnen nächsten Wert.
        var rules = Engine.Rules.RuleSet.Classic with { CardValues = Engine.Rules.CardValueRule.Fixed, Jokers = Engine.Rules.JokerRule.Classic };
        var state = GameSetup.Create(TestGame.Map, [new(SeatKind.Human, 1), new(SeatKind.Human, 2)], rules, 3).Value.State;

        var view = ViewFactory.Create(Guid.Empty, TestGame.Map, state, ["A", "B"], 0);

        Assert.Null(view.NextTradeValue);
        Assert.Equal(44, view.DrawPileCount);
        Assert.Equal(Engine.Rules.JokerRule.Classic, view.Rules.Jokers);
    }

    [Fact]
    public void Events_EveryPrivateEngineEventHasARedaction()
    {
        // Neue private Ereignisse dürfen nicht unbemerkt ungeschwärzt bleiben.
        var privateTypes = typeof(PrivateGameEvent).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(PrivateGameEvent).IsAssignableFrom(t)).Select(t => t.Name).Order().ToArray();

        Assert.Equal(["CardDrawn", "CardsTransferred", "MissionAssigned", "MissionChanged"], privateTypes);
    }
}
