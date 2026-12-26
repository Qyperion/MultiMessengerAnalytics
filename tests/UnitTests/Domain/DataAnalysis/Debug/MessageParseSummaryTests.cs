using AwesomeAssertions;

using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Debug;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Debug;

public class MessageParseSummaryTests
{
    [Fact]
    public void Of_AddsUpTheWordsSentencesEmojisLinksAndReactionsOfEveryMessage()
    {
        // Arrange
        MessageParseDebugInfo[] rows =
        [
            Row() with { Words = ["one", "two"], Sentences = ["One two."], Emojis = ["🙂"], ReactionsCount = 3 },
            Row() with { Words = ["three"], Sentences = ["Three.", "Four."], Links = [Link("a.com")], ReactionsCount = 1 },
            Row() with { IsText = false },
        ];

        // Act
        var summary = MessageParseSummary.Of(rows);

        // Assert
        summary.Messages.Should().Be(3);
        summary.TextMessages.Should().Be(2);
        summary.TotalWords.Should().Be(3);
        summary.TotalSentences.Should().Be(3);
        summary.TotalEmojis.Should().Be(1);
        summary.TotalLinks.Should().Be(1);
        summary.TotalReactions.Should().Be(4);
    }

    [Fact]
    public void Of_CountsDistinctWordsBySpelling_AndDistinctHostsIgnoringCase()
    {
        // Arrange
        MessageParseDebugInfo[] rows =
        [
            Row() with { Words = ["cat", "dog"], Links = [Link("Example.com"), Link("other.org")] },
            Row() with { Words = ["cat", "Cat"], Links = [Link("example.com")] },
        ];

        // Act
        var summary = MessageParseSummary.Of(rows);

        // Assert
        summary.DistinctWords.Should().Be(3);
        summary.DistinctHosts.Should().Be(2);
    }

    [Fact]
    public void Of_CountsMediaAndCalls_WithTheirSizeAndDuration()
    {
        // Arrange
        MessageParseDebugInfo[] rows =
        [
            Row() with { MediaType = MediaType.Photo, MediaSizeBytes = 1_000 },
            Row() with { MediaType = MediaType.Video, MediaSizeBytes = 2_500 },
            Row() with { CallType = CallType.AudioCall, CallDurationSeconds = 65 },
            Row() with { CallType = CallType.VideoCall, CallDurationSeconds = 10 },
            Row(),
        ];

        // Act
        var summary = MessageParseSummary.Of(rows);

        // Assert
        summary.MediaMessages.Should().Be(2);
        summary.TotalMediaSize.Should().Be(new ByteSize(3_500));
        summary.Calls.Should().Be(2);
        summary.TotalCallSeconds.Should().Be(75);
    }

    [Fact]
    public void Of_CountsEditedRepliesQuestionsShoutingAndStretching()
    {
        // Arrange
        MessageParseDebugInfo[] rows =
        [
            Row() with { EditDate = new DateTime(2024, 1, 2), ReplyToMessageId = "0", IsQuestion = true },
            Row() with { IsShouting = true, IsStretching = true, IsQuestion = true },
            Row() with { IsStretching = true },
        ];

        // Act
        var summary = MessageParseSummary.Of(rows);

        // Assert
        summary.EditedMessages.Should().Be(1);
        summary.Replies.Should().Be(1);
        summary.Questions.Should().Be(2);
        summary.Shouting.Should().Be(1);
        summary.Stretching.Should().Be(2);
    }

    [Fact]
    public void Of_ListsCategoriesMostFrequentFirst_AndTiesInTheOrderFirstSeen()
    {
        // Arrange
        MessageParseDebugInfo[] rows =
        [
            Row() with { Category = MessageCompositionCategory.Link },
            Row() with { Category = MessageCompositionCategory.Media },
            Row() with { Category = MessageCompositionCategory.NormalText },
            Row() with { Category = MessageCompositionCategory.NormalText },
        ];

        // Act
        var summary = MessageParseSummary.Of(rows);

        // Assert
        summary.CategoryCounts.Should().Equal(
            (MessageCompositionCategory.NormalText, 2),
            (MessageCompositionCategory.Link, 1),
            (MessageCompositionCategory.Media, 1));
    }

    [Fact]
    public void Of_NoMessages_IsTheEmptySummary()
    {
        // Act
        var summary = MessageParseSummary.Of([]);

        // Assert
        summary.Should().BeEquivalentTo(MessageParseSummary.Empty);
        summary.Messages.Should().Be(0);
        summary.TotalMediaSize.Should().Be(ByteSize.Zero);
        summary.CategoryCounts.Should().BeEmpty();
    }

    [Fact]
    public void Of_ParsedMessages_CountsWhatTheParseFound()
    {
        // Arrange
        var date = new DateTime(2024, 1, 1, 9, 0, 0);
        List<Message> messages =
        [
            TestMessages.Text("1", "a", date, "Hello there. How are you?"),
            TestMessages.Text("2", "b", date.AddMinutes(1), "Fine, see https://example.com", replyTo: "1"),
            new() { MessageId = "3", FromId = "a", Date = date.AddMinutes(2), Media = new Media { Type = MediaType.Photo, Size = 2_048 } },
        ];

        // Act
        var summary = MessageParseSummary.Of(MessageParseDebug.Build(messages, new StatisticsConfiguration()));

        // Assert
        summary.Messages.Should().Be(3);
        summary.TextMessages.Should().Be(2);
        summary.TotalSentences.Should().Be(3);
        summary.TotalLinks.Should().Be(1);
        summary.DistinctHosts.Should().Be(1);
        summary.Questions.Should().Be(1);
        summary.Replies.Should().Be(1);
        summary.MediaMessages.Should().Be(1);
        summary.TotalMediaSize.Should().Be(new ByteSize(2_048));
    }

    [Theory]
    [InlineData(SourceData.All, MessageCompositionCategory.NormalText)]
    [InlineData(SourceData.All & ~SourceData.TextEntities, MessageCompositionCategory.Link)]
    public void Build_LinkBesideAMention_IsReadFromTheText_OnlyWhereTheSourceDoesNotMarkLinks(
        SourceData knownData, MessageCompositionCategory expected)
    {
        // Arrange
        var message = TestMessages.Text("1", "a", new DateTime(2024, 1, 1, 9, 0, 0), "Maria, look at https://example.com today");
        message.Entities = [new TextEntity { Type = TextEntityType.MentionName, Offset = 0, Length = 5, UserId = "b" }];
        var configuration = new StatisticsConfiguration().WithSource(knownData, MediaTypeSet.Attachments);

        // Act
        var rows = MessageParseDebug.Build([message], configuration);

        // Assert
        rows.Single().Category.Should().Be(expected);
    }

    private static LinkInfo Link(string host) => new($"https://{host}/", host);

    private static MessageParseDebugInfo Row() => new()
    {
        Date = new DateTime(2024, 1, 1),
        FromId = "a",
        IsForwarded = false,
        IsText = true,
        Text = string.Empty,
        TextLength = 0,
        Words = [],
        Sentences = [],
        Emojis = [],
        EmojisWithoutLinks = [],
        Links = [],
        TextWithoutLinks = string.Empty,
        UppercaseLetters = 0,
        LowercaseLetters = 0,
        FirstChar = string.Empty,
        LastChar = string.Empty,
        Punctuation = [],
        MediaType = MediaType.None,
        MediaSizeBytes = 0,
        CallType = CallType.None,
        CallDurationSeconds = 0,
        Reactions = [],
        ReactionsCount = 0,
        ReplyToMessageId = string.Empty,
        EditDate = null,
        Category = MessageCompositionCategory.NormalText,
        IsQuestion = false,
        IsShouting = false,
        IsStretching = false,
        IsMicro = false,
        IsLong = false,
    };
}
