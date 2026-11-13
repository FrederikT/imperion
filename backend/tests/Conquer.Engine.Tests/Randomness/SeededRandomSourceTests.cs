using Conquer.Engine.Randomness;

namespace Conquer.Engine.Tests.Randomness;

public class SeededRandomSourceTests
{
    [Fact]
    public void SplitMix64_MatchesReferenceVector()
    {
        // Referenzwerte von SplitMix64 mit Startwert 0 (Vigna, prng.di.unimi.it)
        ulong state = 0;
        Assert.Equal(0xE220A8397B1DCDAFUL, SplitMix64.Next(ref state));
        Assert.Equal(0x6E789E6AA1B965F4UL, SplitMix64.Next(ref state));
        Assert.Equal(0x06C45D188009454FUL, SplitMix64.Next(ref state));
    }

    [Fact]
    public void Xoshiro256StarStar_MatchesReferenceVector()
    {
        // Referenzfolge für den Zustand {1, 2, 3, 4} (C-Referenzimplementierung von Blackman/Vigna)
        var random = new SeededRandomSource(new RandomState(1, 2, 3, 4));

        Assert.Equal(11520UL, random.NextUInt64());
        Assert.Equal(0UL, random.NextUInt64());
        Assert.Equal(1509978240UL, random.NextUInt64());
        Assert.Equal(1215971899390074240UL, random.NextUInt64());
    }

    [Fact]
    public void SameSeed_ProducesSameSequence()
    {
        var a = new SeededRandomSource(42);
        var b = new SeededRandomSource(42);

        Assert.Equal(Enumerable.Range(0, 100).Select(_ => a.NextInt(1000)), Enumerable.Range(0, 100).Select(_ => b.NextInt(1000)));
    }

    [Fact]
    public void DifferentSeeds_ProduceDifferentSequences()
    {
        var a = new SeededRandomSource(1);
        var b = new SeededRandomSource(2);

        Assert.NotEqual(Enumerable.Range(0, 20).Select(_ => a.NextInt(1000)), Enumerable.Range(0, 20).Select(_ => b.NextInt(1000)));
    }

    [Fact]
    public void State_ContinuesSequenceExactly()
    {
        var original = new SeededRandomSource(7);
        _ = original.NextInt(6);
        var resumed = new SeededRandomSource(original.State);

        Assert.Equal(Enumerable.Range(0, 50).Select(_ => original.NextInt(6)), Enumerable.Range(0, 50).Select(_ => resumed.NextInt(6)));
    }

    [Fact]
    public void NextInt_StaysInRangeAndIsRoughlyUniform()
    {
        var random = new SeededRandomSource(2026);
        var counts = new int[6];
        const int draws = 60_000;

        for (var i = 0; i < draws; i++)
        {
            counts[random.NextInt(6)]++;
        }

        // Fester Seed: deterministisch. Toleranz ±5 % um den Erwartungswert 10 000.
        Assert.All(counts, c => Assert.InRange(c, 9_500, 10_500));
    }

    [Fact]
    public void NextInt_UsesHighWordAndRejectsBelowThreshold()
    {
        // Lemire: Ergebnis = oberes 64-Bit-Wort von x * n; verworfen wird, wenn das untere Wort < 2^64 mod n ist.
        // Zustand {1,2,3,4}: der zweite Rohwert ist 0 (unteres Wort 0 < 616) und wird verworfen. Erwartung unabhängig
        // in Python nachgerechnet; Modulo oder das untere Wort ergäben eine andere Folge.
        var random = new SeededRandomSource(new RandomState(1, 2, 3, 4));

        Assert.Equal(
            [0, 0, 65, 65, 32, 876, 459, 574, 157, 784, 68, 708, 584, 896, 841, 87, 221, 0, 652, 638],
            Enumerable.Range(0, 20).Select(_ => random.NextInt(1000)));
    }

    [Fact]
    public void NextInt_ReferenceSequenceForSeed()
    {
        // Regressionsanker: ändert sich die Folge, ändern sich alle Partien zu einem Seed.
        var random = new SeededRandomSource(2026);

        Assert.Equal(ReferenceSeed2026, Enumerable.Range(0, 12).Select(_ => random.NextInt(6)));
    }

    private static readonly int[] ReferenceSeed2026 = [3, 1, 4, 5, 4, 4, 5, 4, 5, 1, 5, 1]; // unabhängig in Python nachgerechnet

    [Fact]
    public void Shuffle_ProducesAllPermutationsUniformly()
    {
        var random = new SeededRandomSource(31);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        const int rounds = 60_000;

        for (var i = 0; i < rounds; i++)
        {
            var key = string.Join(",", random.Shuffle([0, 1, 2]));
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }

        Assert.Equal(6, counts.Count);
        Assert.All(counts.Values, c => Assert.InRange(c, 9_500, 10_500));
    }

    [Fact]
    public void NextInt_OfOneIsAlwaysZero()
    {
        var random = new SeededRandomSource(3);

        Assert.All(Enumerable.Range(0, 10), _ => Assert.Equal(0, random.NextInt(1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NextInt_RejectsNonPositiveBound(int bound)
    {
        var random = new SeededRandomSource(3);

        Assert.Throws<ArgumentOutOfRangeException>(() => random.NextInt(bound));
    }

    [Fact]
    public void ZeroState_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => new SeededRandomSource(new RandomState(0, 0, 0, 0)));
    }

    [Fact]
    public void Shuffle_IsPermutationAndLeavesInputUnchanged()
    {
        var input = Enumerable.Range(0, 42).ToArray();
        var copy = input.ToArray();

        var shuffled = new SeededRandomSource(9).Shuffle(input);

        Assert.Equal(copy, input);
        Assert.Equal(input, shuffled.Order());
        Assert.NotEqual(input, shuffled);
    }
}
