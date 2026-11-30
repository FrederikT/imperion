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

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n\t ")]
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
