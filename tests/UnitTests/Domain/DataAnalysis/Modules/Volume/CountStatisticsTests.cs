using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Volume;

public class CountStatisticsTests
{
    [Theory]
    [MemberData(nameof(MessagesDataGenerator.GetForwardedMessages), MemberType = typeof(MessagesDataGenerator))]
    public void CountStatistics_OnlyForwardedMessages_ShouldCountAllAsForwarded(IReadOnlyCollection<Message> messages)
    {
        // Arrange & Act
        var statistics = new CountStatistics(new MessagesCache(messages), new StatisticsConfiguration());

        // Assert
        statistics.MessagesCount.Should().Be(messages.Count);
        statistics.ForwardedMessagesCount.Should().Be(messages.Count);
    }

    [Fact]
    public void ForwardedShare_IsAFractionOfAllMessages_AndNullWithoutMessages()
    {
        // Arrange
        var start = new DateTime(2025, 1, 1, 12, 0, 0);
        Message[] messages =
        [
            new() { MessageId = "1", FromId = "u1", Date = start, Text = "own", IsForwarded = false },
            new() { MessageId = "2", FromId = "u1", Date = start.AddMinutes(1), Text = "passed on", IsForwarded = true },
            new() { MessageId = "3", FromId = "u1", Date = start.AddMinutes(2), Text = "own again", IsForwarded = false },
            new() { MessageId = "4", FromId = "u1", Date = start.AddMinutes(3), Text = "own too", IsForwarded = false },
        ];

        // Act
        var statistics = new CountStatistics(new MessagesCache(messages), new StatisticsConfiguration());
        var empty = new CountStatistics(new MessagesCache([]), new StatisticsConfiguration());

        // Assert
        statistics.ForwardedShare.Should().Be(0.25);
        empty.ForwardedShare.Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(MessagesDataGenerator.GetMessagesWithEmptyText), MemberType = typeof(MessagesDataGenerator))]
    [MemberData(nameof(MessagesDataGenerator.GetMessagesWithNullText), MemberType = typeof(MessagesDataGenerator))]
    public void CountStatistics_MessagesWithoutText_ShouldHaveZeroWordsAndChars(IReadOnlyCollection<Message> messages)
    {
        // Arrange & Act
        var statistics = new CountStatistics(new MessagesCache(messages), new StatisticsConfiguration());

        // Assert
        statistics.MessagesCount.Should().Be(messages.Count);
        statistics.WordsCount.Should().Be(0);
        statistics.CharsCount.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(MessagesDataGenerator.GetRandomMessages), MemberType = typeof(MessagesDataGenerator))]
    public void CountStatistics_RandomMessages_ShouldCalculateValidStatistics(IReadOnlyCollection<Message> messages)
    {
        // Arrange & Act
        var statistics = new CountStatistics(new MessagesCache(messages), new StatisticsConfiguration());

        // Assert
        statistics.MessagesCount.Should().Be(messages.Count);
        statistics.WordsCount.Should().BeGreaterThanOrEqualTo(0);
        statistics.CharsCount.Should().BeGreaterThanOrEqualTo(0);
        statistics.LinesCount.Should().BeGreaterThanOrEqualTo(0);
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("word", 1)]
    [InlineData("two words", 2)]
    [InlineData("three words? here!", 3)]
    [InlineData("still.three.words", 3)]
    public void CountStatistics_PredefinedText_ShouldProperlyCountWords(string messageText, int wordsCount)
    {
        // Arrange
        var message = MessagesBuilder.CreateMessageFromText(messageText);

        // Act
        var statistics = new CountStatistics(new MessagesCache([message]), new StatisticsConfiguration());

        // Assert
        statistics.WordsCount.Should().Be(wordsCount);
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("word", 4)]
    [InlineData("two words", 9)]
    [InlineData("three words? here!", 18)]
    [InlineData("still.three.words", 17)]
    public void CountStatistics_PredefinedText_ShouldProperlyCountChars(string messageText, int charsCount)
    {
        // Arrange
        var message = MessagesBuilder.CreateMessageFromText(messageText);

        // Act
        var statistics = new CountStatistics(new MessagesCache([message]), new StatisticsConfiguration());

        // Assert
        statistics.CharsCount.Should().Be(charsCount);
    }

    [Fact]
    public void MicroMessagesCount_ShouldCountOnlyShortMessages()
    {
        // Arrange — text lengths 4, 6, 1, 250; the cutoff is <5.
        var messages = new[]
        {
            MessagesBuilder.CreateMessageFromText("abcd"),
            MessagesBuilder.CreateMessageFromText("abcdef"),
            MessagesBuilder.CreateMessageFromText("a"),
            MessagesBuilder.CreateMessageFromText(new string('x', 250)),
        };

        // Act
        var statistics = new CountStatistics(new MessagesCache(messages), new StatisticsConfiguration());

        // Assert
        statistics.MicroMessagesCount.Should().Be(2);
    }

    [Fact]
    public void LongMessagesCount_ShouldCountOnlyLongMessages()
    {
        // Arrange — text lengths 4, 6, 250, 201, 200; the cutoff is >=200.
        var messages = new[]
        {
            MessagesBuilder.CreateMessageFromText("abcd"),
            MessagesBuilder.CreateMessageFromText("abcdef"),
            MessagesBuilder.CreateMessageFromText(new string('x', 250)),
            MessagesBuilder.CreateMessageFromText(new string('y', 201)),
            MessagesBuilder.CreateMessageFromText(new string('z', 200)),
        };

        // Act
        var statistics = new CountStatistics(new MessagesCache(messages), new StatisticsConfiguration());

        // Assert
        statistics.LongMessagesCount.Should().Be(3);
    }

    [Fact]
    public void MicroMessagesCount_RespectsConfiguredThreshold()
    {
        // Arrange — text lengths 4, 6, 1, 250; a configured cutoff of <7 captures the first three.
        var messages = new[]
        {
            MessagesBuilder.CreateMessageFromText("abcd"),
            MessagesBuilder.CreateMessageFromText("abcdef"),
            MessagesBuilder.CreateMessageFromText("a"),
            MessagesBuilder.CreateMessageFromText(new string('x', 250)),
        };
        var configuration = new StatisticsConfiguration { MicroMessageMaxLength = 7 };

        // Act
        var statistics = new CountStatistics(new MessagesCache(messages), configuration);

        // Assert
        statistics.MicroMessagesCount.Should().Be(3);
    }

    [Fact]
    public void LongMessagesCount_RespectsConfiguredThreshold()
    {
        // Arrange — text lengths 250, 201, 200; a configured cutoff of >=201 captures only the first two.
        var messages = new[]
        {
            MessagesBuilder.CreateMessageFromText(new string('x', 250)),
            MessagesBuilder.CreateMessageFromText(new string('y', 201)),
            MessagesBuilder.CreateMessageFromText(new string('z', 200)),
        };
        var configuration = new StatisticsConfiguration { LongMessageMinLength = 201 };

        // Act
        var statistics = new CountStatistics(new MessagesCache(messages), configuration);

        // Assert
        statistics.LongMessagesCount.Should().Be(2);
    }

    [Fact]
    public void MeanMessageLength_RetainsDecimalPrecision()
    {
        // Arrange — lengths {199, 200} → arithmetic mean is 199.5, not truncated to 199.
        var messages = new[]
        {
            MessagesBuilder.CreateMessageFromText(new string('a', 199)),
            MessagesBuilder.CreateMessageFromText(new string('b', 200)),
        };

        // Act
        var statistics = new CountStatistics(new MessagesCache(messages), new StatisticsConfiguration());

        // Assert
        statistics.MeanMessageLength.Should().BeApproximately(199.5, 1e-9);
    }

    [Fact]
    public void LongMessageBoundary_Length200_IsLong()
    {
        // Arrange
        var messages = new[]
        {
            MessagesBuilder.CreateMessageFromText(new string('a', 200))
        };

        // Act
        var statistics = new CountStatistics(new MessagesCache(messages), new StatisticsConfiguration());

        // Assert
        statistics.LongMessagesCount.Should().Be(1);
    }

    [Fact]
    public void EffortIndex_AllShortMessages_ShouldBeNearZero()
    {
        // Arrange
        var messages = Enumerable.Range(0, 20)
            .Select(_ => MessagesBuilder.CreateMessageFromText("ok"))
            .ToList();

        // Act
        var statistics = new CountStatistics(new MessagesCache(messages), new StatisticsConfiguration());

        // Assert
        statistics.EffortIndex.Should().BeLessThan(0.05);
    }

    [Fact]
    public void EffortIndex_AllLongMessages_ShouldBeNearOne()
    {
        // Arrange
        var messages = Enumerable.Range(0, 20)
            .Select(_ => MessagesBuilder.CreateMessageFromText(new string('x', 400)))
            .ToList();

        // Act
        var statistics = new CountStatistics(new MessagesCache(messages), new StatisticsConfiguration());

        // Assert
        statistics.EffortIndex.Should().BeGreaterThan(0.95);
    }

    [Fact]
    public void Percentages_NoMessages_HaveNoValue()
    {
        // Arrange & Act
        var statistics = new CountStatistics(new MessagesCache(Array.Empty<Message>()), new StatisticsConfiguration());

        // Assert
        statistics.MicroMessagesCount.Should().Be(0);
        statistics.LongMessagesCount.Should().Be(0);
        statistics.MicroMessagesPercentage.Should().BeNull();
        statistics.LongMessagesPercentage.Should().BeNull();
        statistics.EffortIndex.Should().BeNull();
    }

    [Fact]
    public void Lengths_OfASideThatSentOnlyMedia_AreLeftOut_WhileItsCountsStayZero()
    {
        // Arrange
        var start = new DateTime(2025, 1, 1, 12, 0, 0);
        var messages = Enumerable.Range(0, 3)
            .Select(index => new Message
            {
                MessageId = index.ToString(CultureInfo.InvariantCulture),
                FromId = "u1",
                Date = start.AddMinutes(index),
                Media = new() { Type = MediaType.Photo },
            })
            .ToList();

        // Act
        var statistics = new CountStatistics(new MessagesCache(messages), new StatisticsConfiguration());

        // Assert
        statistics.MessagesCount.Should().Be(3);
        statistics.TextMessagesCount.Should().Be(0);
        statistics.WordsCount.Should().Be(0);
        statistics.CharsCount.Should().Be(0);
        statistics.MicroMessagesCount.Should().Be(0);
        statistics.LongMessagesCount.Should().Be(0);
        statistics.ModeMessageLength.Should().BeNull();
        statistics.MedianMessageLength.Should().BeNull();
        statistics.MeanMessageLength.Should().BeNull();
        statistics.ModeWordLength.Should().BeNull();
        statistics.MedianWordLength.Should().BeNull();
        statistics.MeanWordLength.Should().BeNull();
        statistics.EffortIndex.Should().BeNull();
    }

    [Fact]
    public void WordLengths_AreLeftOut_ForTextWithoutWords_WhileTheMessageLengthsStay()
    {
        // Arrange
        var messages = new[] { MessagesBuilder.CreateMessageFromText("!!!"), MessagesBuilder.CreateMessageFromText("?") };

        // Act
        var statistics = new CountStatistics(new MessagesCache(messages), new StatisticsConfiguration());

        // Assert
        statistics.MeanMessageLength.Should().Be(2);
        statistics.EffortIndex.Should().NotBeNull();
        statistics.ModeWordLength.Should().BeNull();
        statistics.MedianWordLength.Should().BeNull();
        statistics.MeanWordLength.Should().BeNull();
    }

    [Fact]
    public void VocabularyRichness_IsNull_BelowOneWindowOfWords()
    {
        // Arrange
        int window = StatisticsConstants.Vocabulary.RichnessWindowWords;

        // Act
        var belowWindow = new CountStatistics(new MessagesCache([TextMessage(0, DistinctWords(window - 1))]), new StatisticsConfiguration());
        var oneWindow = new CountStatistics(new MessagesCache([TextMessage(0, DistinctWords(window))]), new StatisticsConfiguration());

        // Assert
        belowWindow.VocabularyRichness.Should().BeNull();
        oneWindow.VocabularyRichness.Should().Be(1);
    }

    [Fact]
    public void VocabularyRichness_OfOneVocabulary_HardlyDependsOnHowMuchIsWritten()
    {
        // Arrange — the same 200 words drawn at random, 1 000 words of them and ten times as many.
        var little = DrawnMessages(new Random(5), count: 100);
        var plenty = DrawnMessages(new Random(7), count: 1000);

        // Act
        var fewWords = new CountStatistics(new MessagesCache(little), new StatisticsConfiguration());
        var manyWords = new CountStatistics(new MessagesCache(plenty), new StatisticsConfiguration());

        // Assert
        fewWords.VocabularyRichness.Should().NotBeNull();
        manyWords.VocabularyRichness.Should().BeApproximately(fewWords.VocabularyRichness!.Value, 0.02);
        DistinctShare(manyWords).Should().BeLessThan(DistinctShare(fewWords) / 5);
    }

    [Fact]
    public void VocabularyRichness_IsLeftOut_ForMessagesOutOfWritingOrder()
    {
        // Arrange
        var messages = DrawnMessages(new Random(5), count: 100);

        // Act
        var inOrder = new CountStatistics(new MessagesCache(messages), new StatisticsConfiguration());
        var outOfOrder = new CountStatistics(new MessagesCache(messages), new StatisticsConfiguration(), inWritingOrder: false);

        // Assert
        inOrder.VocabularyRichness.Should().NotBeNull();
        outOfOrder.VocabularyRichness.Should().BeNull();
        outOfOrder.WordsCount.Should().Be(inOrder.WordsCount);
        outOfOrder.MeanMessageLength.Should().Be(inOrder.MeanMessageLength);
    }

    [Fact]
    public void LongestMessagesSelections_HaveNoVocabularyRichness_WhileTheParticipantKeepsTheirs()
    {
        // Arrange
        var (messages, users) = TextConversation.Build(1000, 300);

        // Act
        var analysis = Analyses.PrivateChat("private", "Private", messages, users);
        var participant = analysis.UsersStatistics.Single(stats => stats.User?.Id == "u1");

        // Assert
        participant.CountStatistics.VocabularyRichness.Should().NotBeNull();
        participant.TopCountStatistics.Should().HaveCount(StatisticsConstants.TopMessages.TopCounts.Length)
            .And.OnlyContain(selection => selection.VocabularyRichness == null && selection.WordsCount > 0);
    }

    [Fact]
    public void CountStatistics_WordLengthStats_ShouldMatchExpandedWordLengthSemantics()
    {
        // Arrange
        var messages = new[]
        {
            MessagesBuilder.CreateMessageFromText("a bb ccc dddd"),
            MessagesBuilder.CreateMessageFromText("ee fff ggg"),
        };

        // Act
        var statistics = new CountStatistics(new MessagesCache(messages), new StatisticsConfiguration());

        // Assert
        statistics.ModeWordLength.Should().Be(3);
        statistics.MedianWordLength.Should().Be(3);
        statistics.MeanWordLength.Should().BeApproximately(18.0 / 7.0, 0.0001);
    }

    private static double DistinctShare(CountStatistics statistics) =>
        (double)statistics.VocabularyDiversity / statistics.WordsCount;

    private static Message TextMessage(int index, string text) => new()
    {
        MessageId = index.ToString(CultureInfo.InvariantCulture),
        FromId = "u1",
        Date = new DateTime(2025, 1, 1, 12, 0, 0).AddMinutes(index),
        Text = text,
    };

    private static List<Message> DrawnMessages(Random random, int count)
    {
        const int wordsPerMessage = 10;
        const int vocabularySize = 200;
        return
        [
            .. Enumerable.Range(0, count).Select(index => TextMessage(index,
                string.Join(' ', Enumerable.Range(0, wordsPerMessage).Select(_ => SyntheticWord(random.Next(vocabularySize)))))),
        ];
    }

    private static string DistinctWords(int count) => string.Join(' ', Enumerable.Range(0, count).Select(SyntheticWord));

    private static string SyntheticWord(int index) => "w" + index.ToString("D4", CultureInfo.InvariantCulture);
}
