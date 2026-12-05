using System.Collections.Immutable;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.Rules;
using Conquer.Engine.State;

namespace Conquer.Application.Views;

/// <summary>Öffentliche Angaben zu einem Sitz.</summary>
public sealed record PlayerSummary(
    int Id,
    string Name,
    SeatKind Kind,
    int ColorId,
    bool Eliminated,
    int Territories,
    int Armies,
    int Cards,
    int ArmiesToPlace,
    bool Resigned = false,
    string? Dice = null,
    string? Pattern = null);

/// <summary>Besitz und Truppen eines Landes (öffentlich).</summary>
public sealed record TerritoryView(string Id, int Owner, int Armies);

/// <summary>
/// Sicht eines Sitzes auf die Partie (ARCHITECTURE §3, MULTIPLAYER §5). Enthält nie den Zufallszustand, nie die
/// Reihenfolge der Stapel und nie fremde Handkarten. <see cref="Viewer"/> = <c>null</c> ist die Zuschauersicht.
/// </summary>
public sealed record PlayerView
{
    public required Guid GameId { get; init; }

    public required long Version { get; init; }

    public required string MapId { get; init; }

    public required int? Viewer { get; init; }

    public required GamePhase Phase { get; init; }

    public required int Turn { get; init; }

    public required int CurrentPlayer { get; init; }

    public required ImmutableArray<int> TurnOrder { get; init; }

    public required int PlacementQuota { get; init; }

    public required ImmutableArray<PlayerSummary> Players { get; init; }

    public required ImmutableArray<TerritoryView> Territories { get; init; }

    public required PendingOccupation? Occupation { get; init; }

    /// <summary>GR-A-08: offener Angriff, der auf die Verteidigerwahl wartet (öffentlich: Würfelzahl, kein Ergebnis).</summary>
    public PendingAttack? PendingAttack { get; init; }

    /// <summary>GR-P (ADR-0008): laufende Pause mit Ende und Stimmen fürs vorzeitige Weiterspielen (öffentlich).</summary>
    public PauseState? Pause { get; init; }

    public required bool ConqueredThisTurn { get; init; }

    /// <summary>GR-B-05: in diesem Zug schon bewegt (dann kein „Zurück zum Angriff“).</summary>
    public bool FortifiedThisTurn { get; init; }

    public required int? Winner { get; init; }

    public required int DrawPileCount { get; init; }

    public required int DiscardPileCount { get; init; }

    public required int TradeCount { get; init; }

    /// <summary>Einheiten für den nächsten Tausch (GR-K-02); <c>null</c> bei festen Werten, die von den Symbolen abhängen (GR-K-03).</summary>
    public required int? NextTradeValue { get; init; }

    public required bool TradeBonusUsedThisTurn { get; init; }

    /// <summary>Nur die eigene Hand des Betrachters; leer für Zuschauer.</summary>
    public required ImmutableArray<string> Hand { get; init; }

    /// <summary>Regeloptionen der Partie (öffentlich, `GAME_MODES.md`).</summary>
    public required RuleSet Rules { get; init; }

    /// <summary>GR-S-09: nur die eigene Mission des Betrachters; <c>null</c> für Zuschauer und ohne Missionsmodus.</summary>
    public required MissionAssignment? Mission { get; init; }

    /// <summary>F-68: Fortschritt der eigenen Mission (Teilziele); leer für Zuschauer und ohne Missionsmodus.</summary>
    public ImmutableArray<MissionGoal> MissionProgress { get; init; } = [];

    /// <summary>GR-S-10: alle Missionen (Index = Spieler-ID), erst bei Spielende; sonst leer.</summary>
    public required ImmutableArray<MissionAssignment> RevealedMissions { get; init; }
}

/// <summary>Karte in einer Ereignisfassung ohne Kartenidentität (für andere Sitze).</summary>
public sealed record CardDrawnRedacted(int PlayerId) : GameEvent;

/// <summary>Kartenübergabe ohne Kartenidentität (für andere Sitze).</summary>
public sealed record CardsTransferredRedacted(int FromPlayer, int ToPlayer, int Count) : GameEvent;

/// <summary>Erzeugt Sichten und filtert Ereignisse je Empfänger.</summary>
public static class ViewFactory
{
    public static PlayerView Create(Guid gameId, MapDefinition map, GameState state, IReadOnlyList<string> names, int? viewer,
        IReadOnlyList<string?>? dice = null, IReadOnlyList<string?>? patterns = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(names);
        ArgumentOutOfRangeException.ThrowIfNotEqual(names.Count, state.Players.Length, nameof(names));
        if (viewer is { } seat && (seat < 0 || seat >= state.Players.Length))
        {
            throw new ArgumentOutOfRangeException(nameof(viewer), viewer, "Unbekannter Sitz.");
        }

        return new PlayerView
        {
            GameId = gameId,
            Version = state.Version,
            MapId = state.MapId,
            Viewer = viewer,
            Phase = state.Phase,
            Turn = state.Turn,
            CurrentPlayer = state.CurrentPlayer,
            TurnOrder = state.TurnOrder,
            PlacementQuota = state.PlacementQuota,
            Players = [.. state.Players.Select(p => new PlayerSummary(
                p.Id, names[p.Id], p.Kind, p.ColorId, p.Eliminated, state.TerritoryCount(p.Id), state.ArmiesOnBoard(p.Id),
                state.Hands[p.Id].Length, p.ArmiesToPlace, p.Resigned, dice?.ElementAtOrDefault(p.Id), patterns?.ElementAtOrDefault(p.Id)))],
            Territories = [.. state.Territories.Select(kv => new TerritoryView(kv.Key, kv.Value.Owner, kv.Value.Armies))],
            Occupation = state.Occupation,
            PendingAttack = state.PendingAttack,
            Pause = state.Pause,
            ConqueredThisTurn = state.ConqueredThisTurn,
            FortifiedThisTurn = state.FortifiedThisTurn,
            Winner = state.Winner,
            DrawPileCount = state.DrawPile.Length,
            DiscardPileCount = state.DiscardPile.Length,
            TradeCount = state.TradeCount,
            NextTradeValue = CardDeck.ValueRule(state.Rules).NextValue(state.TradeCount + 1),
            TradeBonusUsedThisTurn = state.TradeBonusUsedThisTurn,
            Hand = viewer is { } v ? state.Hands[v] : [],
            Rules = state.Rules,
            Mission = viewer is { } own && !state.Missions.IsDefaultOrEmpty ? state.Missions[own] : null,
            MissionProgress = viewer is { } me ? MissionRules.Progress(map, state, me) : [],
            RevealedMissions = state.Phase == GamePhase.GameOver && !state.Missions.IsDefaultOrEmpty ? state.Missions : [],
        };
    }

    /// <summary>
    /// Ereignisse für einen Empfänger: private Ereignisse anderer Sitze werden geschwärzt; Missionsereignisse anderer
    /// Sitze entfallen ganz (GR-S-09), weil schon ihr Zeitpunkt nichts verraten soll, was nicht ohnehin öffentlich ist.
    /// </summary>
    public static ImmutableArray<GameEvent> EventsFor(IEnumerable<GameEvent> events, int? viewer)
    {
        ArgumentNullException.ThrowIfNull(events);
        return [.. events.Select(e => e switch
        {
            PrivateGameEvent p when p.Recipient == viewer => e,
            CardDrawn d => new CardDrawnRedacted(d.PlayerId),
            CardsTransferred t => new CardsTransferredRedacted(t.FromPlayer, t.ToPlayer, t.Cards.Length),
            MissionAssigned or MissionChanged => null,
            PrivateGameEvent => throw new InvalidOperationException($"Privates Ereignis {e.GetType().Name} ohne Schwärzung."),
            _ => e,
        }).OfType<GameEvent>()];
    }
}
