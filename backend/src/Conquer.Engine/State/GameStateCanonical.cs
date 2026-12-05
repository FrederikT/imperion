using System.Globalization;
using System.Text;

namespace Conquer.Engine.State;

/// <summary>
/// Kanonische Textform eines <see cref="GameState"/>: vollständig, deterministisch und plattformunabhängig.
/// Grundlage für Inhaltsvergleiche (die Record-Gleichheit vergleicht <c>ImmutableArray</c> nur per Referenz),
/// Golden-Master-Tests und Prüfsummen von Snapshots. Enthält den Zufallszustand und ist daher serverintern.
/// </summary>
public static class GameStateCanonical
{
    /// <summary>
    /// Schemaversion der Textform; erhöhen, wenn sich das Format ändert. Format 5 enthält die Zeile <c>missions=</c> nur im
    /// Missionsmodus, die Felder <c>stalled,resigned</c> einer <c>player=</c>-Zeile nur, wenn eines gesetzt ist
    /// (GR-S-11/GR-S-12), die Zeile <c>pendingAttack=</c> nur bei offener Verteidigung (GR-A-08) und <c>pause=</c> nur während einer Pause, das Zeitlimit je Zug in <c>rules=</c> nur, wenn gesetzt, und <c>fortified=</c> nur nach einer Bewegung (GR-B-05)
    /// (ADR-0008), sodass bestehende
    /// Zustände (und ihre Golden-Werte) unverändert bleiben.
    /// </summary>
    public const int FormatVersion = 5;

    public static string ToCanonicalString(this GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.Append(inv, $"format={FormatVersion}\n");
        sb.Append(inv, $"version={state.Version}\n");
        sb.Append(inv, $"map={state.MapId}\n");
        var r = state.Rules;
        // Zeitlimit (F-60) nur, wenn gesetzt: bestehende Golden-Werte bleiben gleich
        var timer = r.TurnTimeLimitMinutes > 0 ? string.Create(inv, $",{r.TurnTimeLimitMinutes}min") : "";
        sb.Append(inv, $"rules={r.Victory},{r.Fortify},{r.CardValues},{r.Jokers},{r.DefenderDice},{r.TwoPlayer},{r.InitialPlacementPerTurn}{timer}\n");
        sb.Append(inv, $"phase={state.Phase}\n");
        foreach (var p in state.Players)
        {
            var stall = p.StalledTurns != 0 || p.Resigned ? string.Create(inv, $",{p.StalledTurns},{p.Resigned}") : "";
            sb.Append(inv, $"player={p.Id},{p.Kind},{p.ColorId},{p.StartingArmies},{p.ArmiesToPlace},{p.Eliminated}{stall}\n");
        }

        sb.Append(inv, $"order={string.Join(',', state.TurnOrder)}\n");
        sb.Append(inv, $"turnIndex={state.TurnIndex}\n");
        sb.Append(inv, $"turn={state.Turn}\n");
        sb.Append(inv, $"quota={state.PlacementQuota}\n");
        var occ = state.Occupation;
        var occupation = occ is null ? "-" : string.Create(inv, $"{occ.From},{occ.To},{occ.MinArmies},{occ.MaxArmies}");
        sb.Append(inv, $"occupation={occupation}\n");
        if (state.Pause is { } pause)
        {
            // Nur während einer Pause (GR-P, ADR-0008), damit bestehende Golden-Werte gleich bleiben
            sb.Append(inv, $"pause={pause.Until.UtcTicks},{pause.RequestedBy},{string.Join(';', pause.ResumeVotes)}\n");
        }

        if (state.PendingAttack is { } pa)
        {
            // Nur bei offener Verteidigung (GR-A-08), damit bestehende Golden-Werte gleich bleiben
            sb.Append(inv, $"pendingAttack={pa.From},{pa.To},{pa.AttackerDice},{pa.DefenderId}\n");
        }
        var winner = state.Winner is { } w ? w.ToString(inv) : "-";
        sb.Append(inv, $"winner={winner}\n");
        sb.Append(inv, $"conquered={state.ConqueredThisTurn}\n");
        if (state.FortifiedThisTurn)
        {
            // Nur nach einer Bewegung (GR-B-05), damit bestehende Golden-Werte gleich bleiben
            sb.Append("fortified=True\n");
        }

        foreach (var (id, t) in state.Territories)
        {
            sb.Append(inv, $"territory={id},{t.Owner},{t.Armies}\n");
        }

        for (var i = 0; i < state.Hands.Length; i++)
        {
            sb.Append(inv, $"hand={i}:{string.Join(',', state.Hands[i])}\n");
        }

        sb.Append(inv, $"draw={string.Join(',', state.DrawPile)}\n");
        sb.Append(inv, $"discard={string.Join(',', state.DiscardPile)}\n");
        sb.Append(inv, $"trades={state.TradeCount},{state.TradeBonusUsedThisTurn}\n");
        if (!state.Missions.IsDefaultOrEmpty)
        {
            sb.Append(inv, $"missions={string.Join(',', state.Missions.Select(m => string.Create(inv, $"{m.MissionId}{(m.Fallback ? "*" : "")}")))}\n");
        }

        var rnd = state.Random;
        sb.Append(inv, $"random={rnd.S0:X16},{rnd.S1:X16},{rnd.S2:X16},{rnd.S3:X16}\n");
        return sb.ToString();
    }

    /// <summary>Inhaltsgleichheit zweier Zustände über die kanonische Form.</summary>
    public static bool ContentEquals(this GameState state, GameState other)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(other);
        return string.Equals(state.ToCanonicalString(), other.ToCanonicalString(), StringComparison.Ordinal);
    }
}
