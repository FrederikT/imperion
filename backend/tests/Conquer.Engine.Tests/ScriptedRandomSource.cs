using Conquer.Engine.Randomness;

namespace Conquer.Engine.Tests;

/// <summary>
/// Liefert vorgegebene Werte (TEST_STRATEGY §2). <see cref="Dice"/> nimmt Augenzahlen 1 … 6 in Wurfreihenfolge:
/// erst alle Angreiferwürfel, dann alle Verteidigerwürfel. Weitere Aufrufe oder unpassende Werte lassen den Test scheitern.
/// </summary>
internal sealed class ScriptedRandomSource(params int[] values) : IRandomSource
{
    private readonly Queue<int> _values = new(values);

    public static ScriptedRandomSource Dice(params int[] faces) => new([.. faces.Select(f => f - 1)]);

    public int Remaining => _values.Count;

    public int NextInt(int maxExclusive)
    {
        if (!_values.TryDequeue(out var v))
        {
            throw new InvalidOperationException("Keine Skriptwerte mehr: die Engine hat mehr Zufall angefordert als erwartet.");
        }

        if (v < 0 || v >= maxExclusive)
        {
            throw new InvalidOperationException($"Skriptwert {v} liegt nicht in [0, {maxExclusive}).");
        }

        return v;
    }
}
