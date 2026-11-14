using Conquer.Engine.Actions;
using Conquer.Engine.Rules;
using Conquer.Engine.State;

namespace Conquer.Engine.Tests;

/// <summary>
/// Deterministischer Test-Bot (kein Teil der Engine, keine KI aus AI.md): wählt in jeder Phase eine gültige Aktion.
/// Dient Simulationen ganzer Partien (Invarianten, Terminierung, Golden Master).
/// </summary>
internal static class SimpleBot
{
    /// <summary>Nächste Aktion für den aktiven Spieler.</summary>
    public static GameAction NextAction(GameState state)
    {
        var map = Scenario.Map;
        var p = state.CurrentPlayer;
        switch (state.Phase)
        {
            case GamePhase.Reinforce or GamePhase.ForcedTrade when FindSet(state, p) is { } set:
                return new TradeCards(set[0], set[1], set[2]);

            case GamePhase.InitialPlacement:
            case GamePhase.Reinforce:
            case GamePhase.ForcedTrade:
                // Alles auf das Frontland mit dem größten Vorsprung vor seinem schwächsten fremden Nachbarn; so wächst
                // ein Stapel, bis ein Angriff lohnt (verhindert Patt bei steigenden Kartenwerten).
                var front = state.Territories
                    .Where(kv => kv.Value.Owner == p && map.NeighborsOf(kv.Key).Any(n => state.Territories[n].Owner != p))
                    .OrderByDescending(kv => kv.Value.Armies - map.NeighborsOf(kv.Key).Where(n => state.Territories[n].Owner != p).Min(n => state.Territories[n].Armies))
                    .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => kv.Key).FirstOrDefault() ?? Scenario.FirstOwned(state, p);
                return new PlaceArmies(front, state.PlacementQuota);

            case GamePhase.Attack:
                var attack = state.Territories
                    .Where(kv => kv.Value.Owner == p && kv.Value.Armies >= 3)
                    .SelectMany(kv => map.NeighborsOf(kv.Key)
                        .Where(n => state.Territories[n].Owner != p && state.Territories[n].Armies < kv.Value.Armies)
                        .Select(n => (From: kv.Key, To: n)))
                    .OrderByDescending(o => state.Territories[o.From].Armies - state.Territories[o.To].Armies)
                    .ThenBy(o => o.From, StringComparer.Ordinal).ThenBy(o => o.To, StringComparer.Ordinal)
                    .Select(o => ((string From, string To)?)o).FirstOrDefault();
                return attack is { } a
                    ? new Attack(a.From, a.To, Combat.MaxAttackDice(state.Territories[a.From].Armies))
                    : new EndAttack();

            case GamePhase.Occupy:
                return new Occupy(state.Occupation!.MaxArmies);

            case GamePhase.Fortify:
                // Binnenland mit den meisten Einheiten an das stärkste Frontland
                var interior = state.Territories
                    .Where(kv => kv.Value.Owner == p && kv.Value.Armies > 1 && map.NeighborsOf(kv.Key).All(n => state.Territories[n].Owner == p))
                    .OrderByDescending(kv => kv.Value.Armies).ThenBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => kv.Key).FirstOrDefault();
                if (interior is not null)
                {
                    var target = state.Territories
                        .Where(kv => kv.Value.Owner == p && map.NeighborsOf(kv.Key).Any(n => state.Territories[n].Owner != p)
                                     && ConnectedFortifyRule.Instance.CanMove(map, state, p, interior, kv.Key))
                        .OrderByDescending(kv => kv.Value.Armies).ThenBy(kv => kv.Key, StringComparer.Ordinal)
                        .Select(kv => kv.Key).FirstOrDefault();
                    if (target is not null)
                    {
                        return new Fortify(interior, target, state.Territories[interior].Armies - 1);
                    }
                }

                return new EndTurn();

            default:
                throw new InvalidOperationException($"Keine Aktion in Phase {state.Phase}.");
        }
    }

    /// <summary>Erster gültiger Satz (GR-K-01) in der Hand, in Handreihenfolge.</summary>
    public static string[]? FindSet(GameState state, int player)
    {
        var hand = state.Hands[player];
        for (var a = 0; a < hand.Length; a++)
        {
            for (var b = a + 1; b < hand.Length; b++)
            {
                for (var c = b + 1; c < hand.Length; c++)
                {
                    var symbols = new[] { hand[a], hand[b], hand[c] }.Select(id => Scenario.Map.GetTerritory(id).Card).ToArray();
                    if (EscalatingCardValues.Instance.IsValidSet(symbols))
                    {
                        return [hand[a], hand[b], hand[c]];
                    }
                }
            }
        }

        return null;
    }
}
