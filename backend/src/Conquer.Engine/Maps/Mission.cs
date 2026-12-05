namespace Conquer.Engine.Maps;

/// <summary>Strukturierte Mission (MAP_DATA §2). Die Erfüllungsprüfung folgt mit dem Missionsmodus (GR-S-03 ff.).</summary>
public abstract record Mission(int Id);

/// <summary>Alle genannten Kontinente besitzen; optional zusätzlich einen beliebigen weiteren (GR-S-04).</summary>
public sealed record ContinentsMission(int Id, IReadOnlyList<string> ContinentIds, bool PlusAnyContinent) : Mission(Id);

/// <summary>Mindestens <paramref name="Count"/> Länder mit je mindestens <paramref name="MinArmiesEach"/> Einheiten (GR-S-06).</summary>
public sealed record TerritoriesMission(int Id, int Count, int MinArmiesEach) : Mission(Id);

/// <summary>
/// Alle Länder der Farbe <paramref name="ColorId"/> erobern; sonst Ersatzauftrag (GR-S-05).
/// Die Farb-ID verweist auf das Theme (<c>data/themes/*/colors.json</c>), nicht auf die Logik.
/// </summary>
public sealed record EliminateColorMission(int Id, int ColorId, TerritoriesMission Fallback) : Mission(Id);

/// <summary>Art eines Teilziels im Missionsfortschritt (F-68).</summary>
public enum MissionGoalKind
{
    Continent,
    AnyContinent,
    Territories,
    Eliminate,
}

/// <summary>
/// Teilziel einer Mission: <see cref="Have"/> von <see cref="Need"/>. Bei <see cref="MissionGoalKind.Eliminate"/> ist
/// <see cref="Have"/> die Zahl der Länder, die der Gegner noch hält (Ziel 0).
/// </summary>
public sealed record MissionGoal(MissionGoalKind Kind, string? ContinentId, int Have, int Need);
