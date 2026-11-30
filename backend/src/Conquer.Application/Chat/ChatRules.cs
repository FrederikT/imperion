using System.Globalization;
using System.Text;
using Conquer.Engine;

namespace Conquer.Application.Chat;

/// <summary>Chatnachricht, wie sie an alle verteilt wird (F-10). Kein Verlauf: Nur wer verbunden ist, sieht sie.</summary>
/// <param name="Scope">„lobby“ oder „game“.</param>
/// <param name="Id">Lobby- bzw. Partie-ID.</param>
/// <param name="Sender">Sitz-Kennung (Lobby) bzw. Sitznummer (Partie) als Text.</param>
public sealed record ChatMessage(string Scope, Guid Id, string Sender, string Name, string Text, DateTimeOffset At);

/// <summary>Prüfung von Chattexten (MULTIPLAYER §6): Länge, Steuerzeichen, Leerraum.</summary>
public static class ChatRules
{
    private const char ZeroWidthJoiner = '\u200D';

    public const int MaxLength = 200;

    /// <summary>
    /// Harte Obergrenze in UTF-16-Einheiten: Ein Textelement kann beliebig viele kombinierende Zeichen tragen („Zalgo“),
    /// 200 Textelemente wären sonst bis zu 32 KB (Review #49). Emoji brauchen bis zu 4 Einheiten je Zeichen.
    /// </summary>
    public const int MaxUtf16Length = 4 * MaxLength;

    public const string Empty = "chat.empty";
    public const string TooLong = "chat.tooLong";

    /// <summary>
    /// Bereinigt den Text: Steuerzeichen (auch Zeilenumbrüche) werden zu Leerzeichen, mehrfacher Leerraum wird
    /// zusammengefasst, Ränder entfernt. Unsichtbare Formatzeichen (Bidi-Steuerung, Nullbreiten-Zeichen, BOM) fallen weg,
    /// nur der Nullbreiten-Verbinder bleibt für Emoji-Folgen. Danach 1 … <see cref="MaxLength"/> Zeichen (Textelemente)
    /// und höchstens <see cref="MaxUtf16Length"/> UTF-16-Einheiten. HTML wird nicht verändert; die Clients zeigen Text.
    /// </summary>
    public static EngineResult<string> Normalize(string? text)
    {
        var builder = new StringBuilder();
        var space = false;
        foreach (var c in text ?? string.Empty)
        {
            if (char.IsControl(c) || char.IsWhiteSpace(c))
            {
                space = builder.Length > 0;
                continue;
            }

            if (char.GetUnicodeCategory(c) == UnicodeCategory.Format && c != ZeroWidthJoiner)
            {
                continue; // Bidi-Steuerung, Nullbreiten-Zeichen, BOM (Review #49)
            }

            if (space)
            {
                builder.Append(' ');
                space = false;
            }

            builder.Append(c);
        }

        var clean = builder.ToString();
        if (clean.Replace(ZeroWidthJoiner.ToString(), string.Empty, StringComparison.Ordinal).Length == 0)
        {
            return EngineResult<string>.Failure(Empty, "Leere Nachricht.");
        }

        return clean.Length > MaxUtf16Length || new StringInfo(clean).LengthInTextElements > MaxLength
            ? EngineResult<string>.Failure(TooLong, $"Höchstens {MaxLength} Zeichen.")
            : EngineResult<string>.Success(clean);
    }
}
