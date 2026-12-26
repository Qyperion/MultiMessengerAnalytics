using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Styling;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Styling;

public class EmojiChipTests
{
    [Theory]
    [InlineData(0, 40, EmojiChip.MinGlyphPx)]
    [InlineData(20, 40, 33)]
    [InlineData(40, 40, EmojiChip.MaxGlyphPx)]
    [InlineData(5, 0, EmojiChip.MinGlyphPx)]
    public void GlyphSizePx_GrowsWithTheCount_FromTheRarestToTheMostUsed(int count, int maxCount, int expected)
    {
        // Act
        var size = EmojiChip.GlyphSizePx(count, maxCount);

        // Assert
        size.Should().Be(expected);
    }
}
