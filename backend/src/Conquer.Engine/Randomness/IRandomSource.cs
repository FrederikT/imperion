namespace Conquer.Engine.Randomness;

/// <summary>
/// Einzige Zufallsquelle der Engine (ADR-0001). Implementierungen müssen deterministisch sein;
/// <c>System.Random.Shared</c>, <c>Guid</c> oder Uhrzeit sind als Zufall verboten.
/// </summary>
public interface IRandomSource
{
    /// <summary>Gleichverteilte Zahl im Bereich <c>[0, maxExclusive)</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxExclusive"/> ist kleiner als 1.</exception>
    int NextInt(int maxExclusive);
}

/// <summary>Hilfsfunktionen auf <see cref="IRandomSource"/>.</summary>
public static class RandomSourceExtensions
{
    /// <summary>Fisher-Yates-Mischung; liefert eine neue Liste und lässt die Eingabe unverändert.</summary>
    public static IReadOnlyList<T> Shuffle<T>(this IRandomSource random, IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(items);

        var list = items.ToList();
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = random.NextInt(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }

        return list;
    }
}
