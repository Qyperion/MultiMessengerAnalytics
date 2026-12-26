using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class ReactionLabelTests
{
    [Fact]
    public void Glyph_KeepsAStandardEmoji_AndFoldsACustomOneIntoThePlaceholder()
    {
        ReactionLabel.Glyph("👍", isCustomEmoji: false).Should().Be("👍");
        ReactionLabel.Glyph("5368324170671202286", isCustomEmoji: true).Should().Be(ReactionLabel.CustomEmojiGlyph);
    }

    [Fact]
    public void WithCount_PutsTheCountAfterTheGlyph()
    {
        ReactionLabel.WithCount("5368324170671202286", isCustomEmoji: true, 1200)
            .Should().Be($"{ReactionLabel.CustomEmojiGlyph} {NumberFormat.Integer(1200)}");
    }
}
