using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Engagement;

public class ReactionKindsTests
{
    [Theory]
    [InlineData("👍", ReactionKind.Agreement)]
    [InlineData("👌", ReactionKind.Agreement)]
    [InlineData("🙏", ReactionKind.Agreement)]
    [InlineData("🔥", ReactionKind.Delight)]
    [InlineData("💯", ReactionKind.Delight)]
    [InlineData("🎉", ReactionKind.Delight)]
    [InlineData("👏", ReactionKind.Delight)]
    [InlineData("😁", ReactionKind.Laugh)]
    [InlineData("❤", ReactionKind.Love)]
    [InlineData("😢", ReactionKind.Sadness)]
    [InlineData("👎", ReactionKind.Anger)]
    [InlineData("👀", ReactionKind.Surprise)]
    [InlineData("🙈", ReactionKind.Surprise)]
    [InlineData("🤔", ReactionKind.Other)]
    public void Of_PutsAListedEmojiIntoItsKind(string emoji, ReactionKind expected) =>
        ReactionKinds.Of(emoji).Should().Be(expected);

    [Theory]
    [InlineData("❤️")]
    [InlineData("👍🏽")]
    [InlineData("👍🏿")]
    public void Of_IgnoresVariationSelectorsAndSkinTones(string emoji) =>
        ReactionKinds.Of(emoji).Should().NotBe(ReactionKind.Other);

    [Fact]
    public void Of_ACustomEmojiIsCustomWhateverItsId()
    {
        // Act
        var kind = ReactionKinds.Of(new Reaction { Emoji = "👍", IsCustomEmoji = true, Count = 1 });

        // Assert
        kind.Should().Be(ReactionKind.Custom);
    }

    [Fact]
    public void EmojiOf_ListsNothingForTheKindsThatTakeTheRest()
    {
        // Assert
        ReactionKinds.EmojiOf(ReactionKind.Other).Should().BeEmpty();
        ReactionKinds.EmojiOf(ReactionKind.Custom).Should().BeEmpty();
    }

    [Fact]
    public void EmojiOf_EveryListedEmojiComesBackAsItsOwnKind()
    {
        // Act
        var misplaced = ReactionKinds.All
            .SelectMany(kind => ReactionKinds.EmojiOf(kind).Select(emoji => (Emoji: emoji, Kind: kind)))
            .Where(entry => ReactionKinds.Of(entry.Emoji) != entry.Kind)
            .ToList();

        // Assert
        misplaced.Should().BeEmpty();
    }

    [Fact]
    public void Counts_ShareOfAKindIsItsPartOfTheTotal()
    {
        // Arrange
        var statistics = new GivenReactionStatistics(
        [
            new Message
            {
                MessageId = "1",
                Reactions =
                [
                    new Reaction { Emoji = "👍", Count = 1, ReactorUserIds = ["u1"] },
                    new Reaction { Emoji = "🔥", Count = 1, ReactorUserIds = ["u1"] },
                    new Reaction { Emoji = "🔥", Count = 1, ReactorUserIds = ["u2"] },
                ],
            },
        ]);

        // Act
        var counts = statistics.All.Kinds;

        // Assert
        counts.Total.Should().Be(3);
        counts[ReactionKind.Delight].Should().Be(2);
        counts.ShareOf(ReactionKind.Agreement).Should().BeApproximately(1.0 / 3, 1e-9);
        ReactionKindCounts.Empty.ShareOf(ReactionKind.Agreement).Should().Be(0);
    }
}
