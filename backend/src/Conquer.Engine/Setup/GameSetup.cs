using System.Collections.Immutable;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.Randomness;
using Conquer.Engine.Rules;
using Conquer.Engine.State;

namespace Conquer.Engine.Setup;

/// <summary>Sitz beim Partiestart. Namen und Tokens gehören zur Anwendungsschicht, nicht zur Engine.</summary>
/// <param name="ColorId">Farb-ID aus dem Theme, 1 … <see cref="GameSetup.ColorCount"/>.</param>
public sealed record SeatDefinition(SeatKind Kind, int ColorId);

/// <summary>Stabile Fehlercodes des Aufbaus.</summary>
public static class SetupErrors
{
    public const string PlayerCount = "setup.playerCount";
    public const string Color = "setup.color";
    public const string SeatKind = "setup.seatKind";
    public const string UnsupportedRule = "setup.unsupportedRule";
    public const string InitialPlacement = "setup.initialPlacement";
    public const string MapTooSmall = "setup.mapTooSmall";
}

/// <summary>Ergebnis des Aufbaus: Startzustand (Version 0) und die öffentlichen Ereignisse.</summary>
public sealed record SetupOutcome(GameState State, IReadOnlyList<GameEvent> Events);

/// <summary>
/// Partieaufbau (Schritt 7.1): GR-G-01 Spielerzahl, GR-G-02 Zugreihenfolge, GR-G-03 Länderverteilung,
/// GR-G-04 Startkontingent, GR-G-06 zwei Spieler ohne neutrale Armee.
/// </summary>
public static class GameSetup
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 6;
    public const int ColorCount = 6;

    /// <summary>GR-G-07: Farb-ID der neutralen Armee, außerhalb der sechs Spielerfarben (Anzeige grau).</summary>
    public const int NeutralColorId = 0;

    /// <summary>GR-G-04: Startkontingent je Spielerzahl, inklusive der beim Verteilen gesetzten Einheiten.</summary>
    public static int StartingArmies(int playerCount) => playerCount switch
    {
        2 => 40,
        3 => 35,
        4 => 30,
        5 => 25,
        6 => 20,
        _ => throw new ArgumentOutOfRangeException(nameof(playerCount), playerCount, "Erlaubt sind 2 bis 6 Spieler."),
    };

    /// <summary>Baut eine Partie mit dem Seed auf; der Generatorzustand danach liegt im Zustand.</summary>
    public static EngineResult<SetupOutcome> Create(MapDefinition map, IReadOnlyList<SeatDefinition> seats, RuleSet rules, ulong seed) =>
        Create(map, seats, rules, new SeededRandomSource(seed));

    /// <summary>
    /// Kern des Aufbaus. Muster für alle Engine-Operationen: Zustand → frische Quelle → Folgezustand
    /// (<see cref="SeededRandomSource.State"/>). Intern, damit Aufrufer keine Quelle teilen und verändern.
    /// </summary>
    internal static EngineResult<SetupOutcome> Create(MapDefinition map, IReadOnlyList<SeatDefinition> seats, RuleSet rules, SeededRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(seats);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(random);

        var error = Validate(map, seats, rules);
        if (error is not null)
        {
            return EngineResult<SetupOutcome>.Failure(error.Code, error.Message);
        }

        var events = new List<GameEvent>();

        // GR-G-02: zufällige Reihenfolge, der Erste beginnt.
        var turnOrder = random.Shuffle(Enumerable.Range(0, seats.Count)).ToImmutableArray();
        events.Add(new TurnOrderDetermined(turnOrder));

        // GR-G-07 (E-21): Mit neutraler Armee gibt es einen zusätzlichen Sitz (ID nach den gewählten Sitzen), der beim
        // Austeilen als Letzter jeder Runde Länder erhält, aber nie in der Zugreihenfolge steht.
        var neutral = rules.TwoPlayer == TwoPlayerRule.NeutralArmy;
        var neutralId = seats.Count;
        ImmutableArray<int> dealOrder = neutral ? [.. turnOrder, neutralId] : turnOrder;

        // GR-G-03: Länder mischen und reihum in Zugreihenfolge austeilen; je Land 1 Einheit.
        // Vor dem Mischen ordinal sortieren, damit das Ergebnis nicht von der Reihenfolge in map.json abhängt.
        var shuffled = random.Shuffle(map.Territories.Select(t => t.Id).Order(StringComparer.Ordinal));
        var territories = ImmutableSortedDictionary.CreateBuilder<string, TerritoryState>(StringComparer.Ordinal);
        for (var i = 0; i < shuffled.Count; i++)
        {
            var owner = dealOrder[i % dealOrder.Length];
            territories.Add(shuffled[i], new TerritoryState(owner, 1));
            events.Add(new TerritoryAssigned(shuffled[i], owner, 1));
        }

        // GR-G-04 / GR-G-06: Startkontingent inklusive gesetzter Einheiten; bei 2 Spielern 40.
        var starting = StartingArmies(seats.Count);
        var players = seats
            .Select((s, id) =>
            {
                var owned = territories.Values.Count(t => t.Owner == id);
                return new PlayerState(id, s.Kind, s.ColorId, starting, starting - owned);
            })
            .ToImmutableArray();

        if (neutral)
        {
            // GR-G-07: Die Neutralen erhalten dasselbe Startkontingent, sofort gleichmäßig verteilt (reihum über ihre
            // ordinal sortierten Länder, deterministisch). Sie setzen nie, ziehen nie und verteidigen nur.
            var own = territories.Where(t => t.Value.Owner == neutralId).Select(t => t.Key).Order(StringComparer.Ordinal).ToList();
            for (var extra = 0; extra < starting - own.Count; extra++)
            {
                var id = own[extra % own.Count];
                territories[id] = territories[id] with { Armies = territories[id].Armies + 1 };
            }

            events.AddRange(own.Select(id => new ArmiesPlaced(neutralId, id, territories[id].Armies - 1, territories[id].Armies)));
            players = players.Add(new PlayerState(neutralId, SeatKind.Neutral, NeutralColorId, starting, 0));
        }

        events.AddRange(players.Select(p => new StartingArmiesGranted(p.Id, p.StartingArmies, p.ArmiesToPlace)));

        // §1 / GR-A-07: 42 Länderkarten (je Land eine), mit Option Joker zusätzlich 2 Joker (GR-K-06), gemischt als
        // Nachziehstapel. Nach der Länderverteilung gemischt, damit die Verteilung zu einem Seed unverändert bleibt.
        var deck = random.Shuffle(CardDeck.All(map, rules)).ToImmutableArray();

        // GR-S-08: Missionen nach dem Stapel, damit Verteilung und Stapel zu einem Seed in beiden Modi gleich bleiben.
        ImmutableArray<MissionAssignment> missions = rules.Victory == VictoryRule.Missions
            ? MissionRules.Assign(map, [.. seats.Select(s => s.ColorId)], random)
            : [];
        events.AddRange(missions.Select((m, seat) => new MissionAssigned(seat, m.MissionId, m.Fallback)));

        var state = new GameState
        {
            Version = 0,
            MapId = map.Id,
            Rules = rules,
            Phase = GamePhase.InitialPlacement,
            Players = players,
            TurnOrder = turnOrder,
            TurnIndex = 0,
            Turn = 0,
            PlacementQuota = 0,
            Territories = territories.ToImmutable(),
            Hands = [.. players.Select(_ => ImmutableArray<string>.Empty)],
            DrawPile = deck,
            DiscardPile = [],
            Random = random.State,
            Missions = missions,
        };

        // GR-G-05: Die Setzrunde beginnt beim Ersten der Zugreihenfolge, der noch Einheiten hat.
        var started = PlacementRules.BeginInitialPlacement(map, state, fromIndex: 0);
        events.AddRange(started.Events);

        return EngineResult<SetupOutcome>.Success(new SetupOutcome(started.State, events));
    }

    private static EngineError? Validate(MapDefinition map, IReadOnlyList<SeatDefinition> seats, RuleSet rules)
    {
        // GR-G-01
        if (seats.Count is < MinPlayers or > MaxPlayers)
        {
            return new EngineError(SetupErrors.PlayerCount, $"Erlaubt sind {MinPlayers} bis {MaxPlayers} Spieler, angegeben: {seats.Count}.");
        }

        if (seats.Any(s => s is null))
        {
            return new EngineError(SetupErrors.SeatKind, "Sitz fehlt.");
        }

        // Neutrale Sitze entstehen nur über TwoPlayer = NeutralArmy (E-5), nie als gewählter Sitz.
        if (seats.Any(s => s.Kind is not (SeatKind.Human or SeatKind.Ai)))
        {
            return new EngineError(SetupErrors.SeatKind, "Sitze müssen Mensch oder KI sein.");
        }

        // §1: sechs Farben, jede höchstens einmal je Partie.
        if (seats.Any(s => s.ColorId is < 1 or > ColorCount))
        {
            return new EngineError(SetupErrors.Color, $"Farb-IDs müssen zwischen 1 und {ColorCount} liegen.");
        }

        if (seats.Select(s => s.ColorId).Distinct().Count() != seats.Count)
        {
            return new EngineError(SetupErrors.Color, "Jede Farbe darf nur einmal vergeben werden.");
        }

        // Undefinierte Werte (z. B. eine Zahl außerhalb der Enum aus dem JSON-Protokoll) nie annehmen (Review #29)
        if (!Enum.IsDefined(rules.Victory) || !Enum.IsDefined(rules.Fortify) || !Enum.IsDefined(rules.CardValues)
            || !Enum.IsDefined(rules.Jokers) || !Enum.IsDefined(rules.DefenderDice) || !Enum.IsDefined(rules.TwoPlayer))
        {
            return new EngineError(SetupErrors.UnsupportedRule, "Unbekannter Wert einer Regeloption.");
        }

        // GR-G-07: neutrale Armee nur bei 2 Spielern (E-5, E-21)
        if (rules.TwoPlayer == TwoPlayerRule.NeutralArmy && seats.Count != 2)
        {
            return new EngineError(SetupErrors.PlayerCount, "Die neutrale Armee gibt es nur bei 2 Spielern.");
        }

        var unsupported = rules.Unsupported();
        if (unsupported.Count > 0)
        {
            return new EngineError(SetupErrors.UnsupportedRule, "Noch nicht implementierte Regeloption: " + string.Join(", ", unsupported));
        }

        if (rules.InitialPlacementPerTurn is < RuleSet.MinInitialPlacementPerTurn or > RuleSet.MaxInitialPlacementPerTurn)
        {
            return new EngineError(SetupErrors.InitialPlacement,
                $"InitialPlacementPerTurn muss zwischen {RuleSet.MinInitialPlacementPerTurn} und {RuleSet.MaxInitialPlacementPerTurn} liegen.");
        }

        if (!RuleSet.TurnTimeLimits.Contains(rules.TurnTimeLimitMinutes))
        {
            return new EngineError(SetupErrors.UnsupportedRule, $"Zeitlimit je Zug muss eines von {string.Join(", ", RuleSet.TurnTimeLimits)} Minuten sein.");
        }

        // GR-S-08: jeder Sitz braucht eine eigene Mission
        if (rules.Victory == VictoryRule.Missions && map.Missions.Count(m => MissionRules.IsAvailable(m, seats.Count)) < seats.Count)
        {
            return new EngineError(SetupErrors.MapTooSmall, $"Karte '{map.Id}' hat zu wenige Missionen für {seats.Count} Spieler.");
        }

        // Jeder Spieler braucht mindestens ein Land, und das Kontingent muss für die verteilten Länder reichen.
        var maxOwned = (map.Territories.Count + seats.Count - 1) / seats.Count;
        if (map.Territories.Count < seats.Count || maxOwned > StartingArmies(seats.Count))
        {
            return new EngineError(SetupErrors.MapTooSmall, $"Karte '{map.Id}' passt nicht zu {seats.Count} Spielern.");
        }

        return null;
    }
}
