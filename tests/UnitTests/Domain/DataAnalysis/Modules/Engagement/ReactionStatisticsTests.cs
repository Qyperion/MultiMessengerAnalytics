using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Engagement;

public class ReactionStatisticsTests
{
    [Fact]
    public void ReactionsByType_PhotoMessages_ShouldBucketCorrectly()
    {
        // Arrange — 2 photo messages with reactions, 1 text message with a reaction.
        var messages = new[]
        {
            CreateMessage(MediaType.Photo, [new Reaction { Emoji = "❤️", Count = 3 }]),
            CreateMessage(MediaType.Photo, [new Reaction { Emoji = "❤️", Count = 1 }, new Reaction { Emoji = "👍", Count = 2 }]),
            CreateMessage(MediaType.None, [new Reaction { Emoji = "👍", Count = 1 }]),
        };

        // Act
        var statistics = new ReactionStatistics(new MessagesCache(messages));

        // Assert
        var photoBucket = statistics.ReactionsByType.Single(x => x.MessageType == MediaType.Photo);
        photoBucket.MessagesCount.Should().Be(2);
        photoBucket.MessagesWithReactionsPercentage.Should().Be(100);
        photoBucket.TotalReactions.Should().Be(6);
        photoBucket.AverageReactionsPerMessage.Should().Be(3);
        photoBucket.TopReactions[0].Emoji.Should().Be("❤️");
    }

    [Fact]
    public void ReactionsByType_NoReactions_ShouldHaveAllZero()
    {
        // Arrange
        var messages = new[]
        {
            CreateMessage(MediaType.Photo, []),
            CreateMessage(MediaType.None, []),
        };

        // Act
        var statistics = new ReactionStatistics(new MessagesCache(messages));

        // Assert
        statistics.ReactionsByType.Should().NotBeEmpty();
        statistics.ReactionsByType.Should().OnlyContain(x =>
            x.TotalReactions == 0 &&
            x.MessagesWithReactionsPercentage == 0 &&
            x.AverageReactionsPerMessage == 0);
    }

    [Fact]
    public void ReactionsByType_MixedTypes_ShouldOrderByTotalReactionsDescending()
    {
        // Arrange — Video > Photo > None in reaction counts.
        var messages = new[]
        {
            CreateMessage(MediaType.Video, [new Reaction { Emoji = "🔥", Count = 10 }]),
            CreateMessage(MediaType.Photo, [new Reaction { Emoji = "❤️", Count = 5 }]),
            CreateMessage(MediaType.None, [new Reaction { Emoji = "👍", Count = 1 }]),
        };

        // Act
        var statistics = new ReactionStatistics(new MessagesCache(messages));

        // Assert
        var totals = statistics.ReactionsByType.Select(x => x.TotalReactions).ToList();
        totals.Should().BeInDescendingOrder();
        statistics.ReactionsByType[0].MessageType.Should().Be(MediaType.Video);
    }

    [Fact]
    public void ReactionsByType_TopReactions_ShouldRespectLimit()
    {
        // Arrange — more distinct reactions on one Photo than the per-type cap allows.
        int cap = StatisticsConstants.Reactions.TopReactionsPerTypeCount;
        var manyReactions = Enumerable.Range(1, cap + 2)
            .Select(i => new Reaction { Emoji = $"e{i}", Count = i })
            .ToList();
        var messages = new[]
        {
            CreateMessage(MediaType.Photo, manyReactions),
        };

        // Act
        var statistics = new ReactionStatistics(new MessagesCache(messages));

        // Assert
        var photoBucket = statistics.ReactionsByType.Single(x => x.MessageType == MediaType.Photo);
        photoBucket.TopReactions.Count.Should().Be(cap);
    }

    [Fact]
    public void EmptyMessagesViaCollectionOverload_ReturnsZeroAcrossAllMetrics()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var statistics = new ReactionStatistics(new MessagesCache(messages));

        // Assert
        statistics.TotalMessages.Should().Be(0);
        statistics.TotalReactions.Should().Be(0);
        statistics.MessagesWithReactions.Should().Be(0);
        statistics.UniqueReactionTypes.Should().Be(0);
        statistics.CustomEmojiReactions.Should().Be(0);
        statistics.StandardEmojiReactions.Should().Be(0);
        statistics.CustomEmojiPercentage.Should().BeNull("there is no reaction to take a share of");
        statistics.AverageReactionsPerMessage.Should().BeNull();
        statistics.TopReactions.Should().BeEmpty();
        statistics.ReactionsByType.Should().BeEmpty();
    }

    [Fact]
    public void CustomEmojiMix_PartitionsCountsAndFoldsCustomIntoOneEntry()
    {
        // Arrange — 7 custom counts (5+2) and 4 standard counts (3+1).
        var messages = new[]
        {
            CreateMessage(MediaType.None, [
                new Reaction { Emoji = "custom-cat", Count = 5, IsCustomEmoji = true },
                new Reaction { Emoji = "❤️", Count = 3, IsCustomEmoji = false },
            ]),
            CreateMessage(MediaType.None, [
                new Reaction { Emoji = "custom-dog", Count = 2, IsCustomEmoji = true },
                new Reaction { Emoji = "👍", Count = 1, IsCustomEmoji = false },
            ]),
        };

        // Act
        var statistics = new ReactionStatistics(new MessagesCache(messages));

        // Assert
        statistics.TotalReactions.Should().Be(11);
        statistics.CustomEmojiReactions.Should().Be(7);
        statistics.StandardEmojiReactions.Should().Be(4);
        statistics.CustomEmojiPercentage.Should().BeApproximately(100.0 * 7 / 11, 0.0001);
        statistics.TopReactions.Select(r => r.Emoji).Should().Equal(ReactionRanking.CustomEmojiKey, "❤️", "👍");
        statistics.TopReactions[0].Count.Should().Be(7);
        statistics.TopReactions[0].IsCustomEmoji.Should().BeTrue();
        statistics.UniqueReactionTypes.Should().Be(4);
    }

    [Fact]
    public void OnlyStandardEmojis_CustomCountersStayZero()
    {
        // Arrange
        var messages = new[]
        {
            CreateMessage(MediaType.None, [new Reaction { Emoji = "❤️", Count = 4, IsCustomEmoji = false }]),
            CreateMessage(MediaType.None, [new Reaction { Emoji = "👍", Count = 2, IsCustomEmoji = false }]),
        };

        // Act
        var statistics = new ReactionStatistics(new MessagesCache(messages));

        // Assert
        statistics.CustomEmojiReactions.Should().Be(0);
        statistics.StandardEmojiReactions.Should().Be(6);
        statistics.CustomEmojiPercentage.Should().Be(0);
    }

    [Fact]
    public void ReceivedByKind_CountsEveryReactionOnTheMessagesByItsKind()
    {
        // Arrange
        var messages = new[]
        {
            CreateMessage(MediaType.None, [new Reaction { Emoji = "👍", Count = 3 }, new Reaction { Emoji = "🔥", Count = 2 }]),
            CreateMessage(MediaType.Photo, [new Reaction { Emoji = "😂", Count = 1 }, new Reaction { Emoji = "x", Count = 4, IsCustomEmoji = true }]),
        };

        // Act
        var statistics = new ReactionStatistics(new MessagesCache(messages));

        // Assert
        statistics.ReceivedByKind[ReactionKind.Agreement].Should().Be(3);
        statistics.ReceivedByKind[ReactionKind.Delight].Should().Be(2);
        statistics.ReceivedByKind[ReactionKind.Laugh].Should().Be(1);
        statistics.ReceivedByKind[ReactionKind.Custom].Should().Be(4);
        statistics.ReceivedByKind.Total.Should().Be(10);
    }

    [Fact]
    public void ReceivedByYear_SplitsTheKindsByTheMessagesYearOldestFirst()
    {
        // Arrange
        var messages = new[]
        {
            CreateMessage(MediaType.None, [new Reaction { Emoji = "👍", Count = 2 }], new DateTime(2025, 3, 1)),
            CreateMessage(MediaType.None, [new Reaction { Emoji = "❤️", Count = 1 }], new DateTime(2023, 12, 31, 23, 0, 0)),
            CreateMessage(MediaType.None, [], new DateTime(2024, 6, 1)),
            CreateMessage(MediaType.None, [new Reaction { Emoji = "🔥", Count = 5 }], new DateTime(2025, 7, 1)),
        };

        // Act
        var years = new ReactionStatistics(new MessagesCache(messages)).ReceivedByYear;

        // Assert
        years.Select(year => year.Year).Should().Equal(2023, 2025);
        years[0].Counts[ReactionKind.Love].Should().Be(1);
        years[1].Counts[ReactionKind.Agreement].Should().Be(2);
        years[1].Counts[ReactionKind.Delight].Should().Be(5);
    }

    [Fact]
    public void ReceivedByYear_IsEmptyWithoutAReaction()
    {
        // Act
        var statistics = new ReactionStatistics(new MessagesCache([CreateMessage(MediaType.None, [])]));

        // Assert
        statistics.ReceivedByYear.Should().BeEmpty();
        statistics.ReceivedByKind.Total.Should().Be(0);
    }

    [Fact]
    public void SeveralReactionsOnAMessage_AreToldApartFromOneAtMost()
    {
        // Arrange
        Message[] single = [CreateMessage(MediaType.None, [new Reaction { Emoji = "👍", Count = 1 }]), CreateMessage(MediaType.None, [])];
        Message[] stacked = [.. single, CreateMessage(MediaType.None, [new Reaction { Emoji = "👍", Count = 1 }, new Reaction { Emoji = "❤️", Count = 1 }])];

        // Act & Assert
        new ReactionStatistics(new MessagesCache(single)).HasMessagesWithSeveralReactions.Should().BeFalse();
        new ReactionStatistics(new MessagesCache(stacked)).HasMessagesWithSeveralReactions.Should().BeTrue();
        new ReactionStatistics(new MessagesCache([CreateMessage(MediaType.None, [])])).HasMessagesWithSeveralReactions.Should().BeFalse();
    }

    private static Message CreateMessage(MediaType type, List<Reaction> reactions, DateTime? date = null)
    {
        return new Message
        {
            MessageId = Guid.NewGuid().ToString(),
            Text = "x",
            Date = date ?? DateTime.UtcNow,
            Media = new() { Type = type },
            Reactions = reactions,
        };
    }
}
