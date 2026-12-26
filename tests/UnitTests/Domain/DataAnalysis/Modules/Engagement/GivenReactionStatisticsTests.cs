using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Engagement;

public class GivenReactionStatisticsTests
{
    [Fact]
    public void Of_CountsEachReactionOnceForEveryKnownReactor()
    {
        // Arrange
        var statistics = new GivenReactionStatistics(
        [
            Reacted("1", new Reaction { Emoji = "👍", Count = 3, ReactorUserIds = ["u1", "u2"] }),
            Reacted("2", new Reaction { Emoji = "🔥", Count = 1, ReactorUserIds = ["u1"] }),
        ]);

        // Assert
        statistics.Of("u1").Total.Should().Be(2);
        statistics.Of("u2").Total.Should().Be(1);
        statistics.Of("u1").Kinds[ReactionKind.Delight].Should().Be(1);
        statistics.All.Total.Should().Be(3);
    }

    [Fact]
    public void Coverage_IsTheShareOfReactionsWithAKnownReactor()
    {
        // Arrange
        var statistics = new GivenReactionStatistics(
        [
            Reacted("1", new Reaction { Emoji = "👍", Count = 3, ReactorUserIds = ["u1"] }),
            Reacted("2", new Reaction { Emoji = "❤", Count = 1 }),
        ]);

        // Assert
        statistics.TotalReactions.Should().Be(4);
        statistics.Coverage.Should().BeApproximately(0.25, 1e-9);
    }

    [Fact]
    public void AReactionOnOnesOwnMessage_IsGivenToNoOne_ButCountsAsAKnownReactor()
    {
        // Arrange
        var own = new Message
        {
            MessageId = "1",
            FromId = "u1",
            Reactions = [new Reaction { Emoji = "👍", Count = 2, ReactorUserIds = ["u1", "u2"] }],
        };

        // Act
        var statistics = new GivenReactionStatistics([own]);

        // Assert
        statistics.Of("u1").Total.Should().Be(0);
        statistics.Of("u1").MostGiven(3).Should().BeEmpty();
        statistics.Of("u2").Total.Should().Be(1);
        statistics.All.Total.Should().Be(1);
        statistics.ReactionsWithKnownReactor.Should().Be(2);
        statistics.Coverage.Should().Be(1);
    }

    [Fact]
    public void Coverage_IsZeroWithoutAReaction()
    {
        // Act
        var statistics = new GivenReactionStatistics([new Message { MessageId = "1", Reactions = [] }]);

        // Assert
        statistics.Coverage.Should().Be(0);
        statistics.All.Total.Should().Be(0);
    }

    [Fact]
    public void Of_AnUnknownPersonGaveNothing()
    {
        // Act
        var statistics = new GivenReactionStatistics([Reacted("1", new Reaction { Emoji = "👍", Count = 1, ReactorUserIds = ["u1"] })]);

        // Assert
        statistics.Of("u9").Total.Should().Be(0);
        statistics.Of("u9").MostGiven(3).Should().BeEmpty();
    }

    [Fact]
    public void MostGiven_RanksByCountThenEmojiAndFoldsCustomEmoji()
    {
        // Arrange
        var statistics = new GivenReactionStatistics(
        [
            Reacted("1", new Reaction { Emoji = "👍", Count = 1, ReactorUserIds = ["u1"] }),
            Reacted("2", new Reaction { Emoji = "👍", Count = 1, ReactorUserIds = ["u1"] }),
            Reacted("3", new Reaction { Emoji = "111", Count = 1, IsCustomEmoji = true, ReactorUserIds = ["u1"] }),
            Reacted("4", new Reaction { Emoji = "222", Count = 1, IsCustomEmoji = true, ReactorUserIds = ["u1"] }),
            Reacted("5", new Reaction { Emoji = "🔥", Count = 1, ReactorUserIds = ["u1"] }),
        ]);

        // Act
        var top = statistics.Of("u1").MostGiven(2);

        // Assert
        top.Should().HaveCount(2);
        top.Should().OnlyContain(reaction => reaction.Count == 2);
        top.Should().ContainSingle(reaction => reaction.IsCustomEmoji);
        top.Should().ContainSingle(reaction => reaction.Emoji == "👍");
    }

    private static Message Reacted(string id, Reaction reaction) => new() { MessageId = id, Reactions = [reaction] };
}
