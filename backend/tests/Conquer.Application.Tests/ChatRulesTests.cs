using Conquer.Application.Chat;

namespace Conquer.Application.Tests;

/// <summary>Chattexte (F-10, MULTIPLAYER §6).</summary>
public sealed class ChatRulesTests
{
    [Theory]
    [InlineData("  Hallo  ", "Hallo")]
    [InlineData("Zeile\r\nzwei\tund\u0000mehr", "Zeile zwei und mehr")]
    [InlineData("<b>fett</b>", "<b>fett</b>")] // Markup bleibt Text; die Clients zeigen nie HTML
    public void NormalizesWhitespaceAndControlCharacters(string input, string expected) =>
        Assert.Equal(expected, ChatRules.Normalize(input).Value);

    [Fact]
    public void DropsInvisibleFormatCharactersButKeepsEmojiSequences()
    {
        Assert.Equal("abc", ChatRules.Normalize("a\u202Eb\u200Bc\uFEFF").Value);
        Assert.Equal("👩\u200D💻", ChatRules.Normalize("👩\u200D💻").Value);
    }

    [Fact]
    public void LimitsCombiningMarks()
    {
        // Ein Textelement mit 1000 kombinierenden Zeichen ist kein „Zeichen“ im Sinne der Grenze (Review #49)
        var zalgo = "a" + new string('\u0301', 1000);
        Assert.Equal(ChatRules.TooLong, ChatRules.Normalize(zalgo).Error!.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n\t ")]
    [InlineData("\u200B\u200D")]
    public void RejectsEmptyMessages(string? input) =>
        Assert.Equal(ChatRules.Empty, ChatRules.Normalize(input).Error!.Code);

    [Fact]
    public void CountsTextElementsUpToTheLimit()
    {
        Assert.True(ChatRules.Normalize(new string('x', ChatRules.MaxLength)).IsSuccess);
        Assert.Equal(ChatRules.TooLong, ChatRules.Normalize(new string('x', ChatRules.MaxLength + 1)).Error!.Code);
        // 200 Emoji (je zwei UTF-16-Einheiten) sind 200 Zeichen, nicht 400
        Assert.True(ChatRules.Normalize(string.Concat(Enumerable.Repeat("🎲", ChatRules.MaxLength))).IsSuccess);
    }
}
