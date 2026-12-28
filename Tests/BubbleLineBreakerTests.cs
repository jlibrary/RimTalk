using RimTalk.UI;
using Xunit;

namespace RimTalk.Tests;

public class BubbleLineBreakerTests
{
    // Han characters are escaped to satisfy CodebaseLanguageTests.
    private const string Han = "\u6211\u4ECA\u5929\u7D2F\u4E86";

    [Theory]
    [InlineData("Hello there friend", '!')]
    [InlineData("Hello there frien", 'd')]
    [InlineData("Hello there", ' ')]
    [InlineData("Unbroken", '.')]
    public void SpacedText_KeepsRegularWrapping(string current, char next)
    {
        Assert.Equal(-1, BubbleLineBreaker.FindCjkBreak(current, next));
    }

    [Theory]
    [InlineData("\uC815\uB9D0 \uC548\uB155\uD558\uC138\uC694", '.')]
    [InlineData("\uC815\uB9D0 \uC548\uB155\uD558\uC138", '\uC694')]
    [InlineData("\u91D1\uC528\uC785\uB2C8\uB2E4", '.')]
    public void Hangul_KeepsRegularWrapping(string current, char next)
    {
        Assert.Equal(-1, BubbleLineBreaker.FindCjkBreak(current, next));
    }

    [Theory]
    [InlineData('!')]
    [InlineData('\u2026')]
    [InlineData('\u201D')]
    [InlineData('\uFF0C')]
    public void Punctuation_StaysWithPrecedingCharacter_InsteadOfDistantSpace(char next)
    {
        string current = "Alice " + Han;
        Assert.Equal(current.Length - 1, BubbleLineBreaker.FindCjkBreak(current, next));
    }

    [Theory]
    [InlineData("\u2026", '\u2026')]
    [InlineData("\uFF1F", '\uFF01')]
    [InlineData("!!", '!')]
    public void PunctuationRun_IsNotSplit(string run, char next)
    {
        Assert.Equal(Han.Length - 1, BubbleLineBreaker.FindCjkBreak(Han + run, next));
    }

    [Theory]
    [InlineData("Alic", 'e')]
    [InlineData("Alice", ',')]
    [InlineData("Alice", ' ')]
    public void EmbeddedWord_MovesToNextLineWhole(string word, char next)
    {
        Assert.Equal(Han.Length, BubbleLineBreaker.FindCjkBreak(Han + word, next));
    }

    [Fact]
    public void OpeningBracket_DoesNotEndLine()
    {
        Assert.Equal(Han.Length, BubbleLineBreaker.FindCjkBreak(Han + "\u300C", '\u6211'));
    }

    [Fact]
    public void CjkOverflow_BreaksAtLineEnd()
    {
        Assert.Equal(Han.Length, BubbleLineBreaker.FindCjkBreak(Han, '\u6211'));
        Assert.Equal(Han.Length, BubbleLineBreaker.FindCjkBreak(Han, ' '));
    }

    [Fact]
    public void SpaceNearerThanCjk_KeepsRegularWrapping()
    {
        Assert.Equal(-1, BubbleLineBreaker.FindCjkBreak(Han + " Alic", 'e'));
    }
}
