using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text;

public class FormattingStatisticsTests
{
    private const int EnoughForAShare = StatisticsConstants.TextHabits.MinTextMessagesForShare;

    private int _nextId;

    private Message Text(int year, params TextEntityType[] marks) => new()
    {
        MessageId = $"m{++_nextId}",
        FromId = "u1",
        Date = new DateTime(year, 3, 1, 12, 0, 0).AddMinutes(_nextId),
        Text = "hello world",
        Entities = [.. marks.Select((mark, index) => new TextEntity { Type = mark, Offset = index, Length = 1 })],
    };

    private IEnumerable<Message> Texts(int year, int count, params TextEntityType[] marks) =>
        Enumerable.Range(0, count).Select(_ => Text(year, marks));

    private static FormattingStatistics Of(IEnumerable<Message> messages) => new(new MessagesCache(messages.ToList()));

    [Fact]
    public void NoTextMessage_HasNoShareAndNoYear()
    {
        // Act
        var formatting = Of([]);

        // Assert
        formatting.TextMessagesCount.Should().Be(0);
        formatting.MessagesWithAnyCount.Should().Be(0);
        formatting.AnyShare.Should().BeNull();
        formatting.ByYear.Should().BeEmpty();
    }

    [Theory]
    [InlineData(TextEntityType.Bold, FormattingKind.Bold)]
    [InlineData(TextEntityType.Italic, FormattingKind.Italic)]
    [InlineData(TextEntityType.Underline, FormattingKind.Underline)]
    [InlineData(TextEntityType.Strikethrough, FormattingKind.Strikethrough)]
    [InlineData(TextEntityType.Spoiler, FormattingKind.Spoiler)]
    [InlineData(TextEntityType.Code, FormattingKind.Code)]
    [InlineData(TextEntityType.Pre, FormattingKind.Code)]
    [InlineData(TextEntityType.Blockquote, FormattingKind.Quote)]
    [InlineData(TextEntityType.TextUrl, FormattingKind.TextLink)]
    [InlineData(TextEntityType.CustomEmoji, FormattingKind.CustomEmoji)]
    public void AMark_CountsAsItsKindOfFormatting(TextEntityType mark, FormattingKind kind)
    {
        // Act
        var formatting = Of([Text(2024, mark)]);

        // Assert
        formatting.MessagesWith(kind).Should().Be(1);
        formatting.MessagesWithAnyCount.Should().Be(1);
    }

    [Theory]
    [InlineData(TextEntityType.Url)]
    [InlineData(TextEntityType.Mention)]
    [InlineData(TextEntityType.MentionName)]
    [InlineData(TextEntityType.Hashtag)]
    [InlineData(TextEntityType.BotCommand)]
    [InlineData(TextEntityType.Other)]
    public void ALinkAMentionOrAHashtag_IsNotFormatting(TextEntityType mark)
    {
        // Act
        var formatting = Of([Text(2024, mark)]);

        // Assert
        formatting.MessagesWithAnyCount.Should().Be(0);
    }

    [Fact]
    public void AMessage_CountsOncePerKind_HoweverManyOfItsFragmentsCarryIt()
    {
        // Arrange — three bold fragments and one of code in one message, inline code and a code block in another.
        Message[] messages =
        [
            Text(2024, TextEntityType.Bold, TextEntityType.Bold, TextEntityType.Bold, TextEntityType.Code),
            Text(2024, TextEntityType.Code, TextEntityType.Pre),
            Text(2024),
        ];

        // Act
        var formatting = Of(messages);

        // Assert
        formatting.MessagesWith(FormattingKind.Bold).Should().Be(1);
        formatting.MessagesWith(FormattingKind.Code).Should().Be(2);
        formatting.MessagesWithAnyCount.Should().Be(2);
        formatting.TextMessagesCount.Should().Be(3);
    }

    [Fact]
    public void AForwardedMessage_IsNotThePersonsOwnText()
    {
        // Arrange
        var forwarded = Text(2024, TextEntityType.Bold);
        forwarded.IsForwarded = true;

        // Act
        var formatting = Of([forwarded, Text(2024)]);

        // Assert
        formatting.TextMessagesCount.Should().Be(1);
        formatting.MessagesWithAnyCount.Should().Be(0);
    }

    [Fact]
    public void AShare_NeedsEnoughTextMessagesUnderIt_TheCountsStay()
    {
        // Arrange
        var few = Of([.. Texts(2024, EnoughForAShare - 2), Text(2024, TextEntityType.Bold)]);
        var enough = Of([.. Texts(2024, EnoughForAShare - 1), Text(2024, TextEntityType.Bold)]);

        // Assert
        few.MessagesWithAnyCount.Should().Be(1);
        few.AnyShare.Should().BeNull();
        few.ShareWith(FormattingKind.Bold).Should().BeNull();
        enough.AnyShare.Should().BeApproximately(1.0 / EnoughForAShare, 1e-9);
        enough.ShareWith(FormattingKind.Bold).Should().BeApproximately(1.0 / EnoughForAShare, 1e-9);
        enough.ShareWith(FormattingKind.Code).Should().Be(0);
    }

    [Fact]
    public void ByYear_GivesEachCalendarYearItsOwnShare_AndLeavesAThinYearBlank()
    {
        // Arrange — 2022: half formatted; 2023: a handful; 2024: none formatted.
        List<Message> messages =
        [
            .. Texts(2022, EnoughForAShare / 2, TextEntityType.Italic),
            .. Texts(2022, EnoughForAShare / 2),
            .. Texts(2023, 3, TextEntityType.Italic),
            .. Texts(2024, EnoughForAShare),
        ];

        // Act
        var formatting = Of(messages);

        // Assert
        formatting.ByYear.Should().Equal(
            new YearShare(2022, 0.5),
            new YearShare(2023, null),
            new YearShare(2024, 0));
        formatting.ShareIn(2022).Should().Be(0.5);
        formatting.ShareIn(2023).Should().BeNull();
        formatting.ShareIn(2021).Should().BeNull();
    }
}
