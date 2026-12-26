using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class TextPreviewTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \r\n ")]
    public void Of_MessageWithoutText_IsEmpty(string? text)
    {
        TextPreview.Of(text).Should().BeEmpty();
    }

    [Fact]
    public void Of_PutsTheTextOnOneLine()
    {
        TextPreview.Of("  first\r\nsecond\nthird  ").Should().Be("first second third");
    }

    [Fact]
    public void Of_KeepsATextOfExactlyMaxLength()
    {
        var text = new string('a', TextPreview.MaxLength);

        TextPreview.Of(text).Should().Be(text);
    }

    [Fact]
    public void Of_CutsALongerText_AndMarksTheCut()
    {
        var text = new string('a', TextPreview.MaxLength) + "bcd";

        TextPreview.Of(text).Should().Be(new string('a', TextPreview.MaxLength) + "…");
    }

    [Theory]
    [InlineData(99, "\uD83D\uDE00")]
    [InlineData(99, "e\u0301")]
    [InlineData(98, "\uD83D\uDC68\u200D\uD83D\uDC69\u200D\uD83D\uDC67")]
    public void Of_CutsBeforeACharacterThatWouldCrossTheLimit_NeverInsideIt(int letters, string character)
    {
        var text = new string('a', letters) + character + "tail";

        TextPreview.Of(text).Should().Be(new string('a', letters) + "…");
    }

    [Fact]
    public void Of_KeepsACharacterThatEndsRightAtTheLimit()
    {
        var text = new string('a', TextPreview.MaxLength - 2) + "\uD83D\uDE00" + "tail";

        TextPreview.Of(text).Should().Be(new string('a', TextPreview.MaxLength - 2) + "\uD83D\uDE00" + "…");
    }
}
