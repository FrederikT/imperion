namespace Conquer.Application.Games;

/// <summary>
/// Muster eines Sitzes auf der Karte (F-70, E-44). Reine Darstellung, keine Spielregel; die Unterscheidung der Spieler
/// tragen Farbe und Symbol, das Muster darf doppelt vorkommen. <c>null</c> heißt Standardmuster des Sitzes.
/// </summary>
public static class MapPattern
{
    public const string Invalid = "pattern.invalid";

    private static readonly HashSet<string> Known = ["none", "stripes", "dots", "cross", "grid", "wave"];

    public static bool IsValid(string? pattern) => pattern is null || Known.Contains(pattern);
}
