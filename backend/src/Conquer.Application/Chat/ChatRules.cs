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
    public const int MaxLength = 200;

    public const string Empty = "chat.empty";
    public const string TooLong = "chat.tooLong";

    /// <summary>
    /// Bereinigt den Text: Steuerzeichen (auch Zeilenumbrüche) werden zu Leerzeichen, mehrfacher Leerraum wird
    /// zusammengefasst, Ränder entfernt. Danach 1 … <see cref="MaxLength"/> Zeichen (Textelemente, nicht UTF-16-Einheiten).
    /// HTML wird nicht verändert; die Clients zeigen Text, nie Markup.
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

            if (space)
            {
                builder.Append(' ');
                space = false;
            }

            builder.Append(c);
        }

        var clean = builder.ToString();
        if (clean.Length == 0)
        {
            return EngineResult<string>.Failure(Empty, "Leere Nachricht.");
        }

        return new StringInfo(clean).LengthInTextElements > MaxLength
            ? EngineResult<string>.Failure(TooLong, $"Höchstens {MaxLength} Zeichen.")
            : EngineResult<string>.Success(clean);
    }
}
