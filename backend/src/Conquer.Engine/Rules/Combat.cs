using System.Collections.Immutable;
using Conquer.Engine.Randomness;
using Conquer.Engine.State;

namespace Conquer.Engine.Rules;

/// <summary>Ergebnis einer Kampfrunde; Würfel absteigend sortiert.</summary>
public sealed record BattleRound(ImmutableArray<int> AttackerDice, ImmutableArray<int> DefenderDice, int AttackerLosses, int DefenderLosses);

/// <summary>
/// Würfelkampf (GR-A-04): beide Seiten absteigend sortieren, paarweise vergleichen; die höhere Zahl gewinnt,
/// Gleichstand gewinnt der Verteidiger. Je verlorenem Vergleich verliert die Seite 1 Einheit.
/// </summary>
public static class Combat
{
    public const int DieSides = 6;
    public const int MaxAttackerDice = 3;
    public const int MaxDefenderDice = 2;

    /// <summary>GR-A-02: erlaubte Würfelzahl des Angreifers bei <paramref name="armies"/> Einheiten im Quellland.</summary>
    public static int MaxAttackDice(int armies) => Math.Min(MaxAttackerDice, armies - 1);

    /// <summary>GR-A-03: höchste erlaubte Würfelzahl des Verteidigers.</summary>
    public static int MaxDefenseDice(int armies) => Math.Min(MaxDefenderDice, armies);

    /// <summary>Würfelt Angreifer zuerst, dann Verteidiger, und wertet aus.</summary>
    public static BattleRound Roll(IRandomSource random, int attackerDice, int defenderDice)
    {
        ArgumentNullException.ThrowIfNull(random);
        var attacker = Enumerable.Range(0, attackerDice).Select(_ => random.NextInt(DieSides) + 1).ToArray();
        var defender = Enumerable.Range(0, defenderDice).Select(_ => random.NextInt(DieSides) + 1).ToArray();
        return Resolve(attacker, defender);
    }

    /// <summary>Reine Auswertung fester Würfel (GR-A-04).</summary>
    public static BattleRound Resolve(IEnumerable<int> attackerDice, IEnumerable<int> defenderDice)
    {
        ArgumentNullException.ThrowIfNull(attackerDice);
        ArgumentNullException.ThrowIfNull(defenderDice);

        var a = attackerDice.OrderDescending().ToImmutableArray();
        var d = defenderDice.OrderDescending().ToImmutableArray();
        if (a.Length is < 1 or > MaxAttackerDice || d.Length is < 1 or > MaxDefenderDice ||
            a.Concat(d).Any(x => x is < 1 or > DieSides))
        {
            throw new ArgumentException("Ungültige Würfel.");
        }

        var attackerLosses = 0;
        var defenderLosses = 0;
        for (var i = 0; i < Math.Min(a.Length, d.Length); i++)
        {
            if (a[i] > d[i])
            {
                defenderLosses++;
            }
            else
            {
                attackerLosses++;
            }
        }

        return new BattleRound(a, d, attackerLosses, defenderLosses);
    }
}

/// <summary>
/// Verteidigungsstrategie (E-6, ADR-0005): Die Engine fragt sie nach der Würfelzahl des Verteidigers und
/// validiert das Ergebnis. Weitere Strategien (manuell, KI) sind vorgesehen.
/// </summary>
public interface IDefenderDiceStrategy
{
    /// <summary>Würfelzahl im Bereich 1 … <see cref="Combat.MaxDefenseDice"/>.</summary>
    int ChooseDice(GameState state, string defendingTerritory, int attackerDice);
}

/// <summary>Standard <c>AutomaticMax</c>: immer die maximal erlaubte Würfelzahl.</summary>
public sealed class AutomaticMaxDefender : IDefenderDiceStrategy
{
    public static AutomaticMaxDefender Instance { get; } = new();

    public int ChooseDice(GameState state, string defendingTerritory, int attackerDice)
    {
        ArgumentNullException.ThrowIfNull(state);
        return Combat.MaxDefenseDice(state.Territories[defendingTerritory].Armies);
    }
}
