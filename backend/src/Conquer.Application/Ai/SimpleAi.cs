using Conquer.Application.Views;
using Conquer.Engine.Actions;
using Conquer.Engine.Maps;
using Conquer.Engine.Randomness;
using Conquer.Engine.Rules;
using Conquer.Engine.State;

namespace Conquer.Application.Ai;

/// <summary>
/// KI-Spieler (AI.md): bekommt nur die Sicht seines Sitzes (keine fremden Karten oder Missionen) und liefert die nächste
/// Aktion. Die Engine prüft jede Aktion; eine abgelehnte KI-Aktion ist ein Fehler.
/// </summary>
public interface IAiPlayer
{
    GameAction NextAction(MapDefinition map, PlayerView view);
}

/// <summary>
/// Stufe „Einfach“ (AI.md, M3): Verstärken an der Front mit Vorrang für fast eroberte Kontinente, Angriff nur mit
/// Überzahl (eigene Einheiten ≥ Ziel + 2), bevorzugt Ziele, die einen Kontinent vervollständigen oder einen fremden
/// Kontinentbonus brechen, Nachrücken je nach Lage, Bewegung aus dem Binnenland an die Front, Tausch sobald möglich.
/// Deterministisch: Gleichstände entscheidet eine eigene, seedbare Zufallsquelle (getrennt vom Spielzufall).
/// </summary>
public sealed class SimpleAi(ulong seed) : IAiPlayer
{
    /// <summary>Mindestvorsprung für einen Angriff (AI.md: eigene Einheiten ≥ Ziel + 2).</summary>
    public const int AttackMargin = 2;

    /// <summary>Einheiten je Setzaktion (E-54).</summary>
    public const int PlacementChunk = 3;

    private readonly SeededRandomSource _random = new(seed);
    private MissionFocus _focus = MissionFocus.None;

    public GameAction NextAction(MapDefinition map, PlayerView view)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(view);
        // Nur die Sicht des eigenen Sitzes, und nur wenn dieser am Zug ist (AI.md, Review #32)
        var me = view.Viewer ?? throw new InvalidOperationException("Die KI braucht die Sicht ihres eigenen Sitzes, keine Zuschauersicht.");
        if (me != view.CurrentPlayer)
        {
            throw new InvalidOperationException($"Sitz {me} ist nicht am Zug (am Zug: {view.CurrentPlayer}).");
        }

        var board = new Board(map, view);
        _focus = MissionFocus.From(map, view);

        return view.Phase switch
        {
            GamePhase.InitialPlacement => Place(board, view, me),
            GamePhase.Reinforce or GamePhase.ForcedTrade => Reinforce(map, board, view, me),
            GamePhase.Attack => Attack(board, me),
            GamePhase.Occupy => Occupy(board, view, me),
            GamePhase.Fortify => Fortify(board, view.Rules.Fortify, me),
            _ => throw new InvalidOperationException($"Keine KI-Aktion in Phase {view.Phase}."),
        };
    }

    // ------------------------------------------------------------------ Verstärken und Karten (AI.md 1, 5)

    private GameAction Reinforce(MapDefinition map, Board board, PlayerView view, int me)
    {
        if (FindSet(map, view.Hand) is { } set)
        {
            return new TradeCards(set[0], set[1], set[2]);
        }

        if (view.PlacementQuota == 0)
        {
            // Pflichttausch ohne gültigen Satz kann nach GR-K-05 nicht vorkommen (ab 5 Karten gibt es immer einen Satz).
            throw new InvalidOperationException("Pflichttausch ohne gültigen Satz.");
        }

        return Place(board, view, me);
    }

    /// <summary>
    /// Höchstens <see cref="PlacementChunk"/> Einheiten je Aktion; danach wird neu bewertet. So verteilt sich ein großes
    /// Kontingent auf mehrere Länder, und Mitspielende sehen jeden Schritt (Feedback 05.12.2026, E-54).
    /// </summary>
    private PlaceArmies Place(Board board, PlayerView view, int me) =>
        new(BestPlacement(board, me), Math.Min(view.PlacementQuota, PlacementChunk));

    /// <summary>Erster gültiger Satz in Handreihenfolge (GR-K-01, GR-K-06).</summary>
    private static string[]? FindSet(MapDefinition map, IReadOnlyList<string> hand)
    {
        for (var a = 0; a < hand.Count; a++)
        {
            for (var b = a + 1; b < hand.Count; b++)
            {
                for (var c = b + 1; c < hand.Count; c++)
                {
                    CardSymbol[] symbols = [CardDeck.SymbolOf(map, hand[a]), CardDeck.SymbolOf(map, hand[b]), CardDeck.SymbolOf(map, hand[c])];
                    if (CardSets.IsValid(symbols))
                    {
                        return [hand[a], hand[b], hand[c]];
                    }
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Frontland mit dem höchsten Wert: Bedrohung durch fremde Nachbarn, Vorrang für Kontinente mit mindestens 50 %
    /// eigenem Besitz. Ein Land, das schon sicher steht (mindestens doppelte Bedrohung + 3), verliert Kontinent- und
    /// Missionsvorrang, damit die KI nicht alles auf ein Land stapelt (E-54).
    /// </summary>
    private string BestPlacement(Board board, int me)
    {
        var front = board.Owned(me).Where(t => board.ForeignNeighbors(t, me).Any()).ToList();
        if (front.Count == 0)
        {
            return board.Owned(me).First();
        }

        return Pick(front, t =>
        {
            var threat = board.ForeignNeighbors(t, me).Max(board.Armies);
            var share = board.ContinentShare(board.ContinentOf(t), me);
            var mission = (_focus.Continents.Contains(board.ContinentOf(t)) ? 60 : 0)
                          + (_focus.TargetPlayer is { } target && board.ForeignNeighbors(t, me).Any(n => board.Owner(n) == target) ? 40 : 0);
            var secure = board.Armies(t) >= (2 * threat) + 3;
            return (secure ? 0 : (share >= 0.5 ? 100 + (share * 100) : 0) + mission) + threat - board.Armies(t) * 0.5;
        });
    }

    // ------------------------------------------------------------------ Angreifen und Nachrücken (AI.md 2, 3)

    private GameAction Attack(Board board, int me)
    {
        var options = board.Owned(me)
            .Where(source => board.Armies(source) >= 2)
            .SelectMany(source => board.ForeignNeighbors(source, me)
                .Where(target => board.Armies(source) >= board.Armies(target) + AttackMargin)
                .Select(target => (Source: source, Target: target)))
            .ToList();
        if (options.Count == 0)
        {
            return new EndAttack();
        }

        var (from, to) = Pick(options, o =>
        {
            var score = board.Armies(o.Source) - board.Armies(o.Target);
            var continent = board.ContinentOf(o.Target);
            if (board.CompletesContinent(o.Target, me))
            {
                score += 50;
            }

            if (board.OwnerOfWholeContinent(continent) is { } owner && owner != me)
            {
                score += 25; // fremden Bonus brechen
            }

            // E-19: leichte Missionskenntnis
            if (_focus.Continents.Contains(continent))
            {
                score += 40;
            }

            if (_focus.TargetPlayer == board.Owner(o.Target))
            {
                score += 40;
            }

            return score;
        });
        return new Attack(from, to, Combat.MaxAttackDice(board.Armies(from)));
    }

    private static Occupy Occupy(Board board, PlayerView view, int me)
    {
        var o = view.Occupation ?? throw new InvalidOperationException("Nachrücken ohne offene Eroberung.");

        // AI.md 3: Hat das Quellland danach keine fremden Nachbarn mehr, rückt alles bis auf 1 nach (Ziel gehört schon uns),
        // sonst max(Würfelzahl der letzten Runde, Hälfte der verfügbaren Einheiten); MinArmies ist die Würfelzahl (GR-A-06).
        var sourceSafe = !board.ForeignNeighbors(o.From, me).Any();
        var armies = sourceSafe ? o.MaxArmies : Math.Max(o.MinArmies, (o.MaxArmies + 1) / 2);
        return new Occupy(Math.Clamp(armies, o.MinArmies, o.MaxArmies));
    }

    // ------------------------------------------------------------------ Bewegen (AI.md 4)

    /// <summary>
    /// Größtes Hinterland (ohne fremde Nachbarn) an die gefährdetste erreichbare Grenze. Bei Nachbar-Regeln nur in ein
    /// angrenzendes Grenzland; da Grenzländer nie Quelle sind, endet auch <c>Unlimited</c> nach wenigen Schritten.
    /// </summary>
    private GameAction Fortify(Board board, FortifyRule rule, int me)
    {
        IEnumerable<string> Reachable(string from) =>
            (rule == FortifyRule.ConnectedOnce ? board.ConnectedOwn(from, me) : board.OwnNeighbors(from, me))
            .Where(t => board.ForeignNeighbors(t, me).Any());

        // Bei Nachbar-Regeln nur Hinterländer, die an ein Grenzland stoßen (Review #57); ConnectedOnce wie bisher
        var interior = board.Owned(me)
            .Where(t => board.Armies(t) > 1 && !board.ForeignNeighbors(t, me).Any())
            .Where(t => rule == FortifyRule.ConnectedOnce || Reachable(t).Any())
            .OrderByDescending(board.Armies).ThenBy(t => t, StringComparer.Ordinal)
            .FirstOrDefault();
        if (interior is null)
        {
            return new EndTurn();
        }

        var reachable = Reachable(interior).ToList();
        if (reachable.Count == 0)
        {
            return new EndTurn();
        }

        var target = Pick(reachable, t => board.ForeignNeighbors(t, me).Max(board.Armies) - board.Armies(t));
        return new Fortify(interior, target, board.Armies(interior) - 1);
    }

    // ------------------------------------------------------------------ Hilfen

    /// <summary>Bestes Element nach Wert; bei Gleichstand entscheidet der eigene Zufall (deterministisch je Seed).</summary>
    private T Pick<T>(IReadOnlyList<T> items, Func<T, double> score)
    {
        var best = items.Max(score);
        var top = items.Where(i => score(i) >= best - 1e-9).ToList();
        return top.Count == 1 ? top[0] : top[_random.NextInt(top.Count)];
    }

    /// <summary>
    /// E-19: leichte Missionskenntnis aus der eigenen Mission (nur die eigene steht in der Sicht): Kontinente der
    /// Mission und der Spieler der Zielfarbe. Ländermissionen brauchen keinen Schwerpunkt; ohne Mission ist alles leer.
    /// </summary>
    private sealed record MissionFocus(IReadOnlySet<string> Continents, int? TargetPlayer)
    {
        public static readonly MissionFocus None = new(new HashSet<string>(StringComparer.Ordinal), null);

        public static MissionFocus From(MapDefinition map, PlayerView view)
        {
            if (view.Mission is not { } own || map.Missions.FirstOrDefault(m => m.Id == own.MissionId) is not { } mission)
            {
                return None;
            }

            return mission switch
            {
                ContinentsMission c => new MissionFocus(c.ContinentIds.ToHashSet(StringComparer.Ordinal), null),
                EliminateColorMission e when !own.Fallback =>
                    new MissionFocus(None.Continents, view.Players.FirstOrDefault(p => p.ColorId == e.ColorId && !p.Eliminated)?.Id),
                _ => None,
            };
        }
    }

    /// <summary>Lagebild aus der Sicht (keine verdeckten Daten).</summary>
    private sealed class Board
    {
        private readonly MapDefinition _map;
        private readonly Dictionary<string, TerritoryView> _territories;

        public Board(MapDefinition map, PlayerView view)
        {
            _map = map;
            _territories = view.Territories.ToDictionary(t => t.Id, StringComparer.Ordinal);
        }

        public int Armies(string id) => _territories[id].Armies;

        public int Owner(string id) => _territories[id].Owner;

        /// <summary>Eigene Länder, ordinal sortiert (deterministische Reihenfolge).</summary>
        public IEnumerable<string> Owned(int me) => _territories.Values.Where(t => t.Owner == me).Select(t => t.Id).Order(StringComparer.Ordinal);

        public IEnumerable<string> ForeignNeighbors(string id, int me) => _map.NeighborsOf(id).Where(n => Owner(n) != me);

        public string ContinentOf(string id) => _map.GetTerritory(id).ContinentId;

        public double ContinentShare(string continent, int me)
        {
            var all = _map.TerritoriesOf(continent);
            return (double)all.Count(t => Owner(t.Id) == me) / all.Count;
        }

        public bool CompletesContinent(string target, int me) =>
            _map.TerritoriesOf(ContinentOf(target)).All(t => t.Id == target || Owner(t.Id) == me);

        public int? OwnerOfWholeContinent(string continent)
        {
            var owners = _map.TerritoriesOf(continent).Select(t => Owner(t.Id)).Distinct().ToList();
            return owners.Count == 1 ? owners[0] : null;
        }

        /// <summary>Angrenzende eigene Länder (AdjacentOnce, Unlimited).</summary>
        public IEnumerable<string> OwnNeighbors(string start, int me) =>
            _map.NeighborsOf(start).Where(n => Owner(n) == me).Order(StringComparer.Ordinal);

        /// <summary>Über eine Kette eigener Länder erreichbare eigene Länder (ohne Start), wie GR-B-01.</summary>
        public IEnumerable<string> ConnectedOwn(string start, int me)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal) { start };
            var queue = new Queue<string>([start]);
            while (queue.Count > 0)
            {
                foreach (var n in _map.NeighborsOf(queue.Dequeue()))
                {
                    if (Owner(n) == me && seen.Add(n))
                    {
                        queue.Enqueue(n);
                    }
                }
            }

            seen.Remove(start);
            return seen.Order(StringComparer.Ordinal);
        }
    }
}
