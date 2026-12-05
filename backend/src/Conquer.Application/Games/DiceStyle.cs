using System.Text.RegularExpressions;

namespace Conquer.Application.Games;

/// <summary>
/// Würfelstil eines Sitzes (F-67): Muster und Flächenfarbe, z. B. <c>stripes #c0392b</c>. Reine Darstellung, keine
/// Spielregel; <c>null</c> heißt Spielerfarbe mit dem Muster des Sitzes auf der Karte.
/// </summary>
public static partial class DiceStyle
{
    public const string Invalid = "dice.invalid";

    public static bool IsValid(string? style) => style is null || Pattern().IsMatch(style);

    [GeneratedRegex("^(solid|stripes|dots|cross|grid|wave|marble|metal) #[0-9a-f]{6}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
