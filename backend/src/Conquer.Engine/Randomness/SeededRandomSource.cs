namespace Conquer.Engine.Randomness;

/// <summary>
/// Interner Zustand des Zufallsgenerators (xoshiro256**). Teil von <c>GameState</c>, damit Partien reproduzierbar
/// und Wiederaufnahmen deterministisch sind. Verlässt den Server nie (ADR-0001, ARCHITECTURE §3).
/// </summary>
public readonly record struct RandomState(ulong S0, ulong S1, ulong S2, ulong S3)
{
    /// <summary>Leitet den Startzustand aus einem Seed ab (SplitMix64, wie von den xoshiro-Autoren empfohlen).</summary>
    public static RandomState FromSeed(ulong seed)
    {
        var x = seed;
        var s0 = SplitMix64.Next(ref x);
        var s1 = SplitMix64.Next(ref x);
        var s2 = SplitMix64.Next(ref x);
        var s3 = SplitMix64.Next(ref x);
        return new RandomState(s0, s1, s2, s3);
    }

    public bool IsZero => S0 == 0 && S1 == 0 && S2 == 0 && S3 == 0;
}

/// <summary>SplitMix64 (Vigna); nur zur Initialisierung.</summary>
public static class SplitMix64
{
    public static ulong Next(ref ulong state)
    {
        state += 0x9E3779B97F4A7C15UL;
        var z = state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}

/// <summary>
/// Seedbare Standardquelle (xoshiro256**, Blackman/Vigna). Ganzzahlen ohne Modulo-Verzerrung (Lemire-Verfahren).
/// Nicht threadsicher; je Aktion wird eine Instanz aus dem Zustand erzeugt und der Folgezustand zurückgeschrieben.
/// </summary>
public sealed class SeededRandomSource : IRandomSource
{
    private ulong _s0;
    private ulong _s1;
    private ulong _s2;
    private ulong _s3;

    public SeededRandomSource(ulong seed)
        : this(RandomState.FromSeed(seed))
    {
    }

    public SeededRandomSource(RandomState state)
    {
        if (state.IsZero)
        {
            throw new ArgumentException("Der Zustand darf nicht vollständig 0 sein.", nameof(state));
        }

        (_s0, _s1, _s2, _s3) = (state.S0, state.S1, state.S2, state.S3);
    }

    /// <summary>Aktueller Zustand; eine neue Instanz mit diesem Zustand setzt die Folge exakt fort.</summary>
    public RandomState State => new(_s0, _s1, _s2, _s3);

    public ulong NextUInt64()
    {
        var result = RotateLeft(_s1 * 5, 7) * 9;
        var t = _s1 << 17;
        _s2 ^= _s0;
        _s3 ^= _s1;
        _s1 ^= _s2;
        _s0 ^= _s3;
        _s2 ^= t;
        _s3 = RotateLeft(_s3, 45);
        return result;
    }

    public int NextInt(int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxExclusive, 1);

        // Lemire: Multiplikation mit Ablehnung im unteren Bereich, damit jede Zahl exakt gleich wahrscheinlich ist.
        var range = (ulong)maxExclusive;
        var threshold = (0UL - range) % range;
        while (true)
        {
            var product = Math.BigMul(NextUInt64(), range, out var low);
            if (low >= threshold)
            {
                return (int)product;
            }
        }
    }

    private static ulong RotateLeft(ulong x, int k) => (x << k) | (x >> (64 - k));
}
