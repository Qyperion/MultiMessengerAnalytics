using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text;

public class WordsStatisticsTests
{
    [Theory]
    [MemberData(nameof(MessagesDataGenerator.GetForwardedMessages), MemberType = typeof(MessagesDataGenerator))]
    [MemberData(nameof(MessagesDataGenerator.GetMessagesWithEmptyText), MemberType = typeof(MessagesDataGenerator))]
    [MemberData(nameof(MessagesDataGenerator.GetMessagesWithNullText), MemberType = typeof(MessagesDataGenerator))]
    public void WordsStatistics_MessagesWithoutOwnText_ShouldReturnEmptyLists(IReadOnlyCollection<Message> messages)
    {
        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.WordsCounts.Should().BeEmpty();
        statistics.CharsCounts.Should().BeEmpty();
        statistics.EmojisCounts.Should().BeEmpty();
    }

    [Fact]
    public void TotalEmojiOccurrences_ReflectsFullSum()
    {
        // Arrange — the same emoji repeated many times; ensures TotalEmojiOccurrences
        // reflects every occurrence (not the size of EmojisCounts after deduplication).
        var text = string.Concat(Enumerable.Repeat("😀", 350));
        var message = new Message
        {
            MessageId = "1",
            FromId = "u1",
            Text = text,
            Date = new DateTime(2024, 1, 1),
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(new[] { message }));

        // Assert
        statistics.TotalEmojiOccurrences.Should().Be(350);
        statistics.EmojisCounts.Should().ContainSingle()
            .Which.Count.Should().Be(350);
    }

    [Fact]
    public void HashtagCounts_HeuristicPath_NormalizesCaseAndStripsHash()
    {
        // Arrange
        var messages = new[]
        {
            Msg("1", "#Vacation and #vacation again"),
            Msg("2", "#Travel #travel #TRAVEL"),
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.HashtagCounts.Should().Contain(h => h.Hashtag == "vacation" && h.Count == 2);
        statistics.HashtagCounts.Should().Contain(h => h.Hashtag == "travel" && h.Count == 3);
        statistics.TotalHashtagOccurrences.Should().Be(5);
    }

    [Fact]
    public void HashtagCounts_RejectsDigitOnlyTags()
    {
        // Arrange & Act
        var statistics = new WordsStatistics(new MessagesCache(new[] { Msg("1", "room #101 and #2024 vs #b2b") }));

        // Assert
        statistics.HashtagCounts.Select(h => h.Hashtag).Should().BeEquivalentTo(["b2b"]);
    }

    [Fact]
    public void HashtagCounts_EntityAuthoritative_OverHeuristic()
    {
        // Arrange
        var entity = new TextEntity { Type = TextEntityType.Hashtag, Offset = 0, Length = 5 }; // "#kept"
        var message = new Message
        {
            MessageId = "1",
            FromId = "u1",
            Text = "#kept #ignored",
            Date = new DateTime(2024, 1, 1),
            Entities = [entity],
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(new[] { message }));

        // Assert
        statistics.HashtagCounts.Select(h => h.Hashtag).Should().Equal("kept");
    }

    private const string TagsAroundAFragment = "#до https://example.com/#intro #після";

    [Theory]
    [InlineData(TagsAroundAFragment)]
    [InlineData("#до і #після")]
    public void HashtagCounts_WithoutEntities_LeaveAUrlFragmentOut(string text)
    {
        // Arrange & Act
        var statistics = new WordsStatistics(new MessagesCache(new[] { Msg("1", text) }));

        // Assert
        statistics.HashtagCounts.Select(h => h.Hashtag).Should().BeEquivalentTo(["до", "після"]);
        statistics.TotalHashtagOccurrences.Should().Be(2);
        statistics.DistinctHashtagCount.Should().Be(2);
    }

    [Theory]
    [InlineData("we use #ASP.NET today", "asp")]
    [InlineData("great #summer.it was", "summer")]
    public void HashtagCounts_WithoutEntities_KeepATagGluedToADomainOrAProductName(string text, string expected)
    {
        // Arrange & Act
        var statistics = new WordsStatistics(new MessagesCache(new[] { Msg("1", text) }));

        // Assert
        statistics.HashtagCounts.Select(h => h.Hashtag).Should().Equal(expected);
    }

    [Fact]
    public void HashtagCounts_WithoutEntities_LeaveATagWithinALinkOut()
    {
        // Arrange & Act
        var statistics = new WordsStatistics(new MessagesCache(new[] { Msg("1", "docs at https://example.com/#ASP.NET and #real") }));

        // Assert
        statistics.HashtagCounts.Select(h => h.Hashtag).Should().Equal("real");
    }

    [Fact]
    public void HashtagCounts_SourceMarkingOnlyMentions_LeavesAUrlFragmentOut()
    {
        // Arrange
        const string text = "@Alex " + TagsAroundAFragment;
        var message = Msg("1", text, new TextEntity { Type = TextEntityType.MentionName, Offset = 0, Length = 5, UserId = "2" });
        var facts = MessageFactsBuilder.BuildAll([message], AnalysisParallelism.For(CancellationToken.None), entitiesAreComplete: false);

        // Act
        var statistics = new WordsStatistics(MessagesCache.FromTextFacts(facts));

        // Assert
        statistics.HashtagCounts.Select(h => h.Hashtag).Should().BeEquivalentTo(["до", "після"]);
        statistics.TotalHashtagOccurrences.Should().Be(2);
    }

    [Fact]
    public void HashtagCounts_EntityAfterAUrl_IsReadAtItsOffsetInTheOriginalText()
    {
        // Arrange
        const string text = "👋 " + TagsAroundAFragment;
        const string url = "https://example.com/#intro";
        var message = Msg(
            "1",
            text,
            new TextEntity { Type = TextEntityType.Url, Offset = text.IndexOf(url, StringComparison.Ordinal), Length = url.Length },
            new TextEntity { Type = TextEntityType.Hashtag, Offset = text.IndexOf("#після", StringComparison.Ordinal), Length = "#після".Length });

        // Act
        var statistics = new WordsStatistics(new MessagesCache(new[] { message }));

        // Assert
        statistics.HashtagCounts.Select(h => h.Hashtag).Should().Equal("після");
        statistics.TotalHashtagOccurrences.Should().Be(1);
    }

    private static Message Msg(string id, string text, params TextEntity[] entities) => new()
    {
        MessageId = id,
        FromId = "u1",
        Text = text,
        Date = new DateTime(2024, 1, 1),
        Entities = entities,
    };

    [Fact]
    public void MessagesWithEmojiPercentage_CountsMessagesNotOccurrences()
    {
        // Arrange — four text messages, two contain at least one emoji.
        // Per-message ratio should be 50 %, regardless of how many emojis each contains.
        var messages = new[]
        {
            new Message { MessageId = "1", FromId = "u1", Text = "Hello there", Date = new DateTime(2024, 1, 1) },
            new Message { MessageId = "2", FromId = "u1", Text = "😀😀😀 lots of emojis", Date = new DateTime(2024, 1, 2) },
            new Message { MessageId = "3", FromId = "u1", Text = "Plain text only", Date = new DateTime(2024, 1, 3) },
            new Message { MessageId = "4", FromId = "u1", Text = "one 🎉 here", Date = new DateTime(2024, 1, 4) },
        };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.MessagesWithEmojiPercentage.Should().BeApproximately(50.0, 0.001);
    }

    [Fact]
    public void WordsAndEmojis_EquallyUsed_RankOrdinally_NotByFirstUse()
    {
        // Arrange
        var messages = new[] { Msg("1", "weekend weekend 🔥"), Msg("2", "blazor blazor 😀") };

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.WordsCounts.Select(word => word.Word).Should().Equal("blazor", "weekend");
        statistics.EmojisCounts.Select(emoji => emoji.Emoji).Should().Equal(new[] { "🔥", "😀" }.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void WordsCounts_KeepTheFullTopOfUncommonWords_WithTheCommonWordsAmongThem()
    {
        // Arrange
        var uncommon = Enumerable.Range(0, StatisticsConstants.Words.MaxTopItems + 1).Select(i => $"word{i}");
        var messages = new[] { "что что что", "так так", string.Join(' ', uncommon) }
            .Select((text, i) => new Message
            {
                Text = text,
                FromId = "1",
                MessageId = i.ToString(CultureInfo.InvariantCulture),
                Date = new DateTime(2021, 1, 1).AddDays(i),
            })
            .ToList();

        // Act
        var statistics = new WordsStatistics(new MessagesCache(messages));

        // Assert
        statistics.WordsCounts.Select(word => word.Word).Should().StartWith(["что", "так"]);
        statistics.WordsCounts.WhereShown(showCommonWords: false, CommonWords.EveryLanguage).Should().HaveCount(StatisticsConstants.Words.MaxTopItems);
    }
}
