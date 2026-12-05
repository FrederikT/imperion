using System.Collections.Immutable;
using Conquer.Engine.Events;
using Conquer.Engine.Maps;
using Conquer.Engine.Randomness;
using Conquer.Engine.State;

namespace Conquer.Engine.Rules;

/// <summary>
/// Missionsmodus (GR-S-03 … GR-S-06, GR-S-08 … GR-S-10): Vergabe beim Aufbau, Ersatzauftrag, Erfüllungsprüfung und
/// Aufdecken bei Spielende. Aktiv nur mit <see cref="VictoryRule.Missions"/>.
/// </summary>
public static class MissionRules
{
    /// <summary>
    /// GR-S-08: Jeder Sitz erhält zufällig eine andere Mission (Missionen vor dem Mischen nach ID sortiert).
    /// GR-S-05: Ist die Zielfarbe nicht im Spiel oder die eigene, gilt sofort der Ersatzauftrag.
    /// </summary>
    internal static ImmutableArray<MissionAssignment> Assign(MapDefinition map, IReadOnlyList<int> colorIds, IRandomSource random)
    {
        var shuffled = random.Shuffle(map.Missions.Where(m => IsAvailable(m, colorIds.Count)).Select(m => m.Id).Order());
        return [.. colorIds.Select((color, seat) =>
        {
            var mission = map.Missions.First(m => m.Id == shuffled[seat]);
            var fallback = mission is EliminateColorMission e && (e.ColorId == color || !colorIds.Contains(e.ColorId));
            return new MissionAssignment(mission.Id, fallback);
        })];
    }

    /// <summary>
    /// E-16: Bei 2 Spielern (21 Länder, 40 Einheiten je Spieler) wäre eine Ländermission mit mindestens 2 Einheiten je Land
    /// (Mission 9) nach der Setzrunde fast immer erfüllt; sie wird dann nicht vergeben.
    /// </summary>
    public static bool IsAvailable(Mission mission, int playerCount)
    {
        ArgumentNullException.ThrowIfNull(mission);
        return !(playerCount == 2 && mission is TerritoriesMission { MinArmiesEach: > 1 });
    }

    /// <summary>
    /// GR-S-05: Wird ein Spieler von einem anderen als dem Missionsinhaber eliminiert, gilt für alle, deren Mission
    /// diese Farbe war, ab sofort der Ersatzauftrag. Liefert die privaten Änderungsereignisse.
    /// </summary>
    internal static (GameState State, ImmutableArray<GameEvent> Events) OnEliminated(MapDefinition map, GameState state, int eliminated, int eliminatedBy)
    {
        if (state.Missions.IsDefaultOrEmpty)
        {
            return (state, []);
        }

        var color = state.Players[eliminated].ColorId;
        var missions = state.Missions;
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        for (var seat = 0; seat < missions.Length; seat++)
        {
            var assignment = missions[seat];
            // Ausgeschiedene Inhaber (auch der gerade Eliminierte) brauchen keinen Ersatzauftrag mehr
            if (seat != eliminatedBy && !state.Players[seat].Eliminated && !assignment.Fallback
                && Find(map, assignment.MissionId) is EliminateColorMission e && e.ColorId == color)
            {
                missions = missions.SetItem(seat, assignment with { Fallback = true });
                events.Add(new MissionChanged(seat, assignment.MissionId, Fallback: true));
            }
        }

        return (state with { Missions = missions }, events.ToImmutable());
    }

    /// <summary>Ob die Mission des Spielers erfüllt ist (GR-S-04 … GR-S-06).</summary>
    public static bool IsFulfilled(MapDefinition map, GameState state, int player)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(state);
        // GR-S-12: Wer aufgegeben hat, kann seine Mission nicht mehr erfüllen.
        if (state.Missions.IsDefaultOrEmpty || state.Players[player].Eliminated || state.Players[player].Resigned)
        {
            return false;
        }

        var assignment = state.Missions[player];
        return Find(map, assignment.MissionId) switch
        {
            ContinentsMission c => OwnsContinents(map, state, player, c),
            TerritoriesMission t => HoldsTerritories(state, player, t),
            EliminateColorMission e when assignment.Fallback => HoldsTerritories(state, player, e.Fallback),
            // Ohne Ersatzauftrag ist die Zielfarbe im Spiel und noch nicht von einem anderen eliminiert worden
            // (OnEliminated); ist sie ausgeschieden, hat der Missionsinhaber sie selbst eliminiert.
            // Invariante: Jede Eliminierung muss über OnEliminated laufen (heute nur AttackRules); ein künftiger Weg
            // (z. B. Sitz verlassen) muss das ebenfalls tun, sonst gilt die Mission hier fälschlich als erfüllt. Eine Aufgabe
            // (GR-S-12) ist keine Eliminierung; der Sitz scheidet erst mit seinem letzten Land aus.
            EliminateColorMission e => state.Players.Any(p => p.ColorId == e.ColorId && p.Eliminated),
            var other => throw new InvalidOperationException($"Unbekannte Mission {other.GetType().Name}."),
        };
    }

    /// <summary>
    /// Fortschritt der Mission (F-68) als Teilziele, abgeleitet aus denselben Regeln wie <see cref="IsFulfilled"/>.
    /// Leer ohne Missionsmodus. Kontinente: besetzte Länder je Kontinent; „Kontinent nach Wahl“: der am weitesten
    /// besetzte übrige Kontinent; Länder: Länder mit genug Einheiten; Farbe besiegen: verbleibende Länder des Gegners.
    /// </summary>
    public static ImmutableArray<MissionGoal> Progress(MapDefinition map, GameState state, int player)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(state);
        // GR-S-12: Ausgeschiedene und Aufgebende können die Mission nicht mehr erfüllen (wie IsFulfilled)
        if (state.Missions.IsDefaultOrEmpty || state.Players[player].Eliminated || state.Players[player].Resigned)
        {
            return [];
        }

        var assignment = state.Missions[player];
        MissionGoal Continent(MissionGoalKind kind, string id) => new(kind, id,
            map.TerritoriesOf(id).Count(t => state.Territories[t.Id].Owner == player), map.TerritoriesOf(id).Count);
        MissionGoal Territories(TerritoriesMission t) => new(MissionGoalKind.Territories, null,
            state.Territories.Values.Count(x => x.Owner == player && x.Armies >= t.MinArmiesEach), t.Count);

        switch (Find(map, assignment.MissionId))
        {
            case ContinentsMission c:
                var goals = c.ContinentIds.Select(id => Continent(MissionGoalKind.Continent, id)).ToList();
                if (c.PlusAnyContinent)
                {
                    // Bestes übriges Gebiet nach Anteil; bei Gleichstand das mit weniger Ländern (schneller erreichbar)
                    goals.Add(map.Continents.Where(x => !c.ContinentIds.Contains(x.Id))
                        .Select(x => Continent(MissionGoalKind.AnyContinent, x.Id))
                        .OrderByDescending(g => (double)g.Have / g.Need).ThenBy(g => g.Need).ThenBy(g => g.ContinentId, StringComparer.Ordinal)
                        .First());
                }

                return [.. goals];
            case TerritoriesMission t:
                return [Territories(t)];
            case EliminateColorMission e when assignment.Fallback:
                return [Territories(e.Fallback)];
            case EliminateColorMission e:
                var target = state.Players.First(p => p.ColorId == e.ColorId).Id;
                return [new MissionGoal(MissionGoalKind.Eliminate, null, state.TerritoryCount(target), 0)];
            case var other:
                throw new InvalidOperationException($"Unbekannte Mission {other.GetType().Name}.");
        }
    }

    /// <summary>
    /// GR-S-08: Sieger nach einer angenommenen Aktion oder <c>null</c>. Die Weltherrschaft (GR-S-02) gewinnt zusätzlich
    /// (E-11). Missionen zählen erst ab Zug 1: geprüft wird die Mission des Handelnden, wenn er in einem Zug gehandelt hat
    /// (<paramref name="actor"/>; <c>null</c> für eine Aktion der Setzrunde), danach die des aktiven Spielers (Zugbeginn).
    /// Der letzte Setzer der Setzrunde gewinnt damit nie vor dem ersten Zug (Review #27).
    /// </summary>
    internal static int? WinnerAfterAction(MapDefinition map, GameState state, int? actor)
    {
        if (WorldDominationVictory.Instance.Winner(map, state) is { } dominator)
        {
            return dominator;
        }

        if (state.Turn < 1)
        {
            return null;
        }

        if (actor is { } a && IsFulfilled(map, state, a))
        {
            return a;
        }

        return IsFulfilled(map, state, state.CurrentPlayer) ? state.CurrentPlayer : null;
    }

    /// <summary>Beendet die Partie mit Sieger (Nachprüfung nach einer Aktion, GR-S-08) und deckt die Missionen auf.</summary>
    internal static (GameState State, ImmutableArray<GameEvent> Events) End(GameState state, int winner)
    {
        var ended = state with
        {
            Phase = GamePhase.GameOver,
            Winner = winner,
            Occupation = null,
            PlacementQuota = 0,
            Players = [.. state.Players.Select(p => p with { ArmiesToPlace = 0 })],
        };
        return (ended,
        [
            new PhaseChanged(state.CurrentPlayer, state.Phase, GamePhase.GameOver),
            new GameWon(winner, state.Turn),
            new MissionsRevealed(state.Missions),
        ]);
    }

    private static Mission Find(MapDefinition map, int missionId) =>
        map.Missions.FirstOrDefault(m => m.Id == missionId) ?? throw new InvalidOperationException($"Mission {missionId} fehlt in der Karte.");

    private static bool HoldsTerritories(GameState state, int player, TerritoriesMission mission) =>
        state.Territories.Values.Count(t => t.Owner == player && t.Armies >= mission.MinArmiesEach) >= mission.Count;

    private static bool OwnsContinents(MapDefinition map, GameState state, int player, ContinentsMission mission)
    {
        bool Owns(string continent) => map.TerritoriesOf(continent).All(t => state.Territories[t.Id].Owner == player);

        if (!mission.ContinentIds.All(Owns))
        {
            return false;
        }

        // GR-S-04: „Kontinent nach Wahl“ = irgendein weiterer vollständig besessener Kontinent
        return !mission.PlusAnyContinent || map.Continents.Any(c => !mission.ContinentIds.Contains(c.Id) && Owns(c.Id));
    }
}
