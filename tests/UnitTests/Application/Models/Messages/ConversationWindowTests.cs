using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Messages;

public class ConversationWindowTests
{
    private static readonly DateTime Start = new(2023, 1, 17, 10, 0, 0);

    [Fact]
    public void Around_AMessageInTheMiddle_HoldsEightBeforeAndEightAfter()
    {
        // Arrange
        var messages = Minutely(40);

        // Act
        var window = Around(messages, "20");

        // Assert
        window.Items.Select(item => item.Message.MessageId).Should().Equal(Ids(12, 28));
        window.Items.Should().ContainSingle(item => item.IsTarget).Which.Message.MessageId.Should().Be("20");
        window.HasEarlier.Should().BeTrue();
        window.HasLater.Should().BeTrue();
    }

    [Fact]
    public void Around_TheFirstAndTheLastMessage_StopsAtTheEndsOfTheConversation()
    {
        // Arrange
        var messages = Minutely(40);

        // Act
        var first = Around(messages, "1");
        var last = Around(messages, "40");

        // Assert
        first.Items.Select(item => item.Message.MessageId).Should().Equal(Ids(1, 9));
        first.HasEarlier.Should().BeFalse();
        first.StartCaption.Should().Be("Start of the conversation");

        last.Items.Select(item => item.Message.MessageId).Should().Equal(Ids(32, 40));
        last.HasLater.Should().BeFalse();
        last.EndCaption.Should().Be("Latest loaded message");
    }

    [Fact]
    public void Around_WithinAPeriod_NamesThePeriodAsItsEnds()
    {
        // Arrange
        var messages = Minutely(5);

        // Act
        var window = Around(messages, "3", withinPeriod: true);

        // Assert
        window.HasEarlier.Should().BeFalse();
        window.HasLater.Should().BeFalse();
        window.StartCaption.Should().Be("Start of the period");
        window.EndCaption.Should().Be("End of the period");
    }

    [Fact]
    public void WithEarlierAndWithLater_WidenTheWindowByAStep()
    {
        // Arrange
        var window = Around(Minutely(100), "50");

        // Act
        var earlier = window.WithEarlier();
        var both = earlier.WithLater();

        // Assert
        earlier.Items.Select(item => item.Message.MessageId).Should().Equal(Ids(50 - 8 - ConversationWindow.Step, 58));
        both.Items.Select(item => item.Message.MessageId)
            .Should().Equal(Ids(50 - 8 - ConversationWindow.Step, 58 + ConversationWindow.Step));
        both.Items.Should().ContainSingle(item => item.IsTarget).Which.Message.MessageId.Should().Be("50");
    }

    [Fact]
    public void WithEarlier_PastTheStart_StopsThere()
    {
        // Arrange
        var window = Around(Minutely(15), "12");

        // Act
        var earlier = window.WithEarlier();

        // Assert
        earlier.Items.First().Message.MessageId.Should().Be("1");
        earlier.HasEarlier.Should().BeFalse();
    }

    [Fact]
    public void MessagesSentInTheSameSecond_ReadInNumericIdOrder()
    {
        // Arrange
        Message[] messages =
        [
            Msg("100", "a", Start),
            Msg("9", "b", Start),
            Msg("10", "a", Start),
        ];

        // Act
        var window = Around(messages, "10");

        // Assert
        window.Items.Select(item => item.Message.MessageId).Should().Equal("9", "10", "100");
    }

    [Fact]
    public void NewDay_IsSetOnTheFirstItem_AndWhereTheDateChanges()
    {
        // Arrange
        Message[] messages =
        [
            Msg("1", "a", Start),
            Msg("2", "b", Start.AddMinutes(1)),
            Msg("3", "a", Start.Date.AddDays(1).AddMinutes(5)),
        ];

        // Act
        var window = Around(messages, "2");

        // Assert
        window.Items.Select(item => item.NewDay).Should().Equal(
            new DateOnly(2023, 1, 17), null, new DateOnly(2023, 1, 18));
    }

    [Fact]
    public void Pause_StartsAtExactlyOneHour()
    {
        // Arrange
        Message[] messages =
        [
            Msg("1", "a", Start),
            Msg("2", "a", Start.AddMinutes(59)),
            Msg("3", "a", Start.AddMinutes(59 + 60)),
        ];

        // Act
        var window = Around(messages, "2");

        // Assert
        window.Items.Select(item => item.Pause).Should().Equal(null, null, "1h later");
    }

    [Fact]
    public void Days_CutTheItemsWhereADayBegins()
    {
        // Arrange
        Message[] messages =
        [
            Msg("1", "a", Start),
            Msg("2", "b", Start.AddMinutes(1)),
            Msg("3", "a", Start.Date.AddDays(1).AddMinutes(5)),
            Msg("4", "b", Start.Date.AddDays(1).AddMinutes(6)),
            Msg("5", "a", Start.Date.AddDays(3)),
        ];

        // Act
        var window = Around(messages, "3");

        // Assert
        window.Days.Select(day => day.Select(item => item.Message.MessageId)).Should().BeEquivalentTo(
            new[] { new[] { "1", "2" }, ["3", "4"], ["5"] }, options => options.WithStrictOrdering());
        window.Days.Should().OnlyContain(day => day[0].NewDay != null);
    }

    [Fact]
    public void Pause_AcrossDays_CountsDaysAndHours_AndComesWithTheNewDay()
    {
        // Arrange
        Message[] messages =
        [
            Msg("1", "a", Start),
            Msg("2", "a", Start.AddDays(4).AddHours(1).AddMinutes(10)),
        ];

        // Act
        var window = Around(messages, "1");

        // Assert
        var second = window.Items[1];
        second.NewDay.Should().Be(new DateOnly(2023, 1, 21));
        second.Pause.Should().Be("4d 1h later");
    }

    [Fact]
    public void SenderChanged_OnANewAuthor_ANewDay_OrAPause()
    {
        // Arrange
        Message[] messages =
        [
            Msg("1", "a", Start),
            Msg("2", "a", Start.AddMinutes(1)),
            Msg("3", "b", Start.AddMinutes(2)),
            Msg("4", "b", Start.AddMinutes(2 + 90)),
            Msg("5", "b", Start.Date.AddDays(1)),
        ];

        // Act
        var window = Around(messages, "3");

        // Assert
        window.Items.Select(item => item.SenderChanged).Should().Equal(true, false, true, true, true);
    }

    [Fact]
    public void ServiceMessage_IsAnItem_AndTheMessageAfterItOpensARun()
    {
        // Arrange
        Message[] messages =
        [
            Msg("1", "a", Start),
            new()
            {
                MessageId = "2",
                Date = Start.AddMinutes(1),
                ServiceAction = new MessageServiceAction { Type = MembershipEventType.Joined, AffectedUserIds = ["c"], ActorUserId = "c" },
            },
            Msg("3", "a", Start.AddMinutes(2)),
        ];

        // Act
        var window = Around(messages, "3");

        // Assert
        window.Items.Should().HaveCount(3);
        window.Items[1].Message.ServiceAction.Should().NotBeNull();
        window.Items[2].SenderChanged.Should().BeTrue();
    }

    [Fact]
    public void ServiceLine_NamingWhoActed_EndsTheirRun_SoTheirNextMessageOpensANewOne()
    {
        // Arrange
        Message[] messages =
        [
            Msg("1", "c", Start),
            new()
            {
                MessageId = "2",
                FromId = "c",
                Date = Start.AddMinutes(1),
                ServiceAction = new MessageServiceAction { Type = MembershipEventType.Joined, AffectedUserIds = ["c"], ActorUserId = "c" },
            },
            Msg("3", "c", Start.AddMinutes(2)),
            new()
            {
                MessageId = "4",
                FromId = "c",
                Date = Start.AddMinutes(3),
                ServiceEvent = new MessageServiceEvent { Kind = ServiceEventKind.MessageUnsent, ActorUserId = "c" },
            },
            Msg("5", "c", Start.AddMinutes(4)),
            Msg("6", "c", Start.AddMinutes(5)),
        ];

        // Act
        var window = Around(messages, "3");

        // Assert
        window.Items.Select(item => item.SenderChanged).Should().Equal(true, false, true, false, true, false);
    }

    [Fact]
    public void ReplyOf_AMessageInTheHistory_GivesItsAuthorAndExcerpt()
    {
        // Arrange
        Message[] messages =
        [
            Msg("1", "a", Start, "first line\nsecond line"),
            Msg("2", "b", Start.AddMinutes(1), "answer", replyTo: "1"),
        ];
        var window = Around(messages, "2");

        // Act
        var reply = window.ReplyOf(messages[1]);

        // Assert
        reply.Should().Be(new ConversationReply("a", "first line second line"));
        window.ReplyOf(messages[0]).Should().BeNull();
    }

    [Theory]
    [InlineData(false, "message outside the loaded history")]
    [InlineData(true, "message outside the period")]
    public void ReplyOf_AMessageOutsideTheMessages_SaysWhereItIs(bool withinPeriod, string excerpt)
    {
        // Arrange
        Message[] messages = [Msg("2", "b", Start, "answer", replyTo: "1")];
        var window = Around(messages, "2", withinPeriod: withinPeriod);

        // Act
        var reply = window.ReplyOf(messages[0]);

        // Assert
        reply.Should().Be(new ConversationReply(null, excerpt));
    }

    [Theory]
    [InlineData(CallType.AudioCall)]
    [InlineData(CallType.VideoCall)]
    public void ReplyOf_ACall_NamesNoMoreThanTheSourceTells(CallType type)
    {
        // Arrange
        Message[] messages =
        [
            new() { MessageId = "1", FromId = "a", Date = Start, Call = new Call { Type = type, Duration = 303 } },
            Msg("2", "b", Start.AddMinutes(1), "answer", replyTo: "1"),
        ];

        // Act
        var kindless = Around(messages, "2", knownData: SourceData.All & ~SourceData.CallKinds).ReplyOf(messages[1]);
        var lengthless = Around(messages, "2", knownData: SourceData.All & ~SourceData.CallKinds & ~SourceData.CallDurations).ReplyOf(messages[1]);

        // Assert
        kindless.Should().Be(new ConversationReply("a", "Call · 5m 3s"));
        lengthless.Should().Be(new ConversationReply("a", "Call · completed"));
    }

    [Fact]
    public void ReplyOf_AServiceLine_QuotesWhatTheLineSays_WithNoAuthorAboveIt()
    {
        // Arrange
        Message[] messages =
        [
            new() { MessageId = "1", Date = Start, ServiceAction = new MessageServiceAction { Type = MembershipEventType.Joined, ActorUserId = "a", AffectedUserIds = ["b"] } },
            new() { MessageId = "2", Date = Start.AddMinutes(1), ServiceEvent = new MessageServiceEvent { Kind = ServiceEventKind.MessageUnsent, ActorUserId = "a" } },
            new() { MessageId = "3", Date = Start.AddMinutes(2), ServiceEvent = new MessageServiceEvent { Kind = ServiceEventKind.ThemeChanged, ActorUserId = "a" } },
            Msg("4", "b", Start.AddMinutes(3), "thanks", replyTo: "1"),
            Msg("5", "b", Start.AddMinutes(4), "why?", replyTo: "2"),
            Msg("6", "b", Start.AddMinutes(5), "pretty", replyTo: "3"),
        ];
        var window = Around(messages, "4");

        // Act
        var replies = messages[3..].Select(window.ReplyOf);

        // Assert
        replies.Should().Equal(
            new ConversationReply(null, "Bob joined — added by Ann"),
            new ConversationReply(null, "Ann deleted a message for everyone"),
            new ConversationReply(null, "Theme changed"));
    }

    [Fact]
    public void Around_AMessageNotInTheHistory_IsEmpty()
    {
        // Act
        var window = Around(Minutely(5), "missing");

        // Assert
        window.IsEmpty.Should().BeTrue();
        window.HasEarlier.Should().BeFalse();
        window.HasLater.Should().BeFalse();
    }

    [Fact]
    public void Index_IsBuiltOncePerMessageCollection()
    {
        // Arrange
        var messages = Minutely(3);

        // Act & Assert
        ConversationIndex.Of(messages).Should().BeSameAs(ConversationIndex.Of(messages));
        ConversationIndex.Of(Minutely(3)).Should().NotBeSameAs(ConversationIndex.Of(messages));
    }

    [Fact]
    public void Attachment_NamesTheMediaOrTheCall()
    {
        // Act & Assert
        ConversationLabels.Attachment(new Message { Media = new Media { Type = MediaType.Sticker } }, SourceData.All).Should().Be("Sticker");
        ConversationLabels.Attachment(new Message { Call = new Call { Type = CallType.AudioCall, Duration = 303 } }, SourceData.All)
            .Should().Be("Audio call · 5m 3s");
        ConversationLabels.Attachment(new Message { Call = new Call { Type = CallType.VideoCall, DiscardReason = CallDiscardReason.Busy } }, SourceData.All)
            .Should().Be("Video call · declined");
        ConversationLabels.Attachment(new Message { Call = new Call { Type = CallType.AudioCall } }, SourceData.All)
            .Should().Be("Audio call · missed");
        ConversationLabels.Attachment(new Message { Call = new Call { Type = CallType.GroupCall, Duration = 3_725 } }, SourceData.All)
            .Should().Be("Group call · 1h 2m");
        ConversationLabels.Attachment(new Message { Text = "plain" }, SourceData.All).Should().BeNull();
    }

    [Fact]
    public void Excerpt_CutsALongTextAndNamesATextlessMessageByItsAttachment()
    {
        // Arrange
        var longText = new string('x', 120);

        // Act & Assert
        ConversationLabels.Excerpt(new Message { Text = longText }, SourceData.All)
            .Should().Be(new string('x', ConversationLabels.ExcerptLength) + "…");
        ConversationLabels.Excerpt(new Message { Media = new Media { Type = MediaType.VoiceMsg } }, SourceData.All).Should().Be("Voice message");
    }

    [Fact]
    public void IsUndescribedService_OnlyForAMessageWithNothingToShow()
    {
        // Arrange
        var pin = new Message { MessageId = "1", Date = Start };
        var membership = new MessageServiceAction { Type = MembershipEventType.TitleChanged, NewTitle = "Club" };

        // Act & Assert
        ConversationLabels.IsUndescribedService(pin).Should().BeTrue();
        ConversationLabels.IsUndescribedService(new Message { Text = "   " }).Should().BeTrue();
        ConversationLabels.IsUndescribedService(new Message { Text = "hi" }).Should().BeFalse();
        ConversationLabels.IsUndescribedService(new Message { Media = new Media { Type = MediaType.Other } }).Should().BeFalse();
        ConversationLabels.IsUndescribedService(new Message { Call = new Call { Type = CallType.AudioCall } }).Should().BeFalse();
        ConversationLabels.IsUndescribedService(new Message { IsForwarded = true }).Should().BeFalse();
        ConversationLabels.IsUndescribedService(new Message { ServiceAction = membership }).Should().BeFalse();
    }

    [Theory]
    [InlineData("uk-UA", "Photo · 94,2 KB")]
    [InlineData("en-US", "Photo · 94.2 KB")]
    public void Attachment_WritesTheSizeInTheRegionalFormat(string culture, string expected)
    {
        // Arrange
        using var _ = CultureScope.Use(culture);

        // Act & Assert
        ConversationLabels.Attachment(new Message { Media = new Media { Type = MediaType.Photo, Size = 96_461 } }, SourceData.All)
            .Should().Be(expected);
    }

    [Fact]
    public void MomentAndDay_NameTheMonthAndTheWeekdayInEnglish_WhateverTheRegionalFormat()
    {
        // Arrange
        using var _ = CultureScope.Use("uk-UA");
        var sent = new DateTime(2023, 1, 17, 13, 56, 29);

        // Act & Assert
        ConversationLabels.Moment(sent).Should().Be("17 January 2023 13:56");
        ConversationLabels.Day(DateOnly.FromDateTime(sent)).Should().Be("Tuesday, 17 January 2023");
    }

    [Fact]
    public void ServiceText_UsesTheMembersTimelineWording()
    {
        // Arrange
        var names = new Dictionary<string, string> { ["c"] = "Carol", ["d"] = "Dan" };
        var added = new MessageServiceAction { Type = MembershipEventType.Joined, AffectedUserIds = ["c"], ActorUserId = "d" };
        var renamed = new MessageServiceAction { Type = MembershipEventType.TitleChanged, NewTitle = "Club" };

        // Act & Assert
        MembershipEventText.Describe(added, names).Should().Be("Carol joined — added by Dan");
        MembershipEventText.Describe(renamed, names).Should().Be("Renamed the group to “Club”");
    }

    [Fact]
    public void ServiceText_OfARename_NamesWhoRenamed_WhenTheSourceTellsIt()
    {
        // Arrange
        var names = new Dictionary<string, string> { ["d"] = "Dan" };
        var renamed = new MessageServiceAction { Type = MembershipEventType.TitleChanged, ActorUserId = "d", NewTitle = "Club" };
        var untitled = new MessageServiceAction { Type = MembershipEventType.TitleChanged, ActorUserId = "d" };
        var byUnknown = new MessageServiceAction { Type = MembershipEventType.TitleChanged, ActorUserId = "5002", NewTitle = "Club" };
        var byNoOne = new MessageServiceAction { Type = MembershipEventType.TitleChanged };

        // Act & Assert
        MembershipEventText.Describe(renamed, names).Should().Be("Dan renamed the group to “Club”");
        MembershipEventText.Describe(untitled, names).Should().Be("Dan renamed the group");
        MembershipEventText.Describe(byUnknown, names).Should().Be("No name · 5002 renamed the group to “Club”");
        MembershipEventText.Describe(byNoOne, names).Should().Be("Renamed the group");
    }

    [Fact]
    public void ServiceText_WritesAnUnknownMemberLikeANamelessOne()
    {
        // Arrange
        var names = new Dictionary<string, string> { ["d"] = "Dan" };
        var joined = new MessageServiceAction { Type = MembershipEventType.Joined, AffectedUserIds = ["5001"], ActorUserId = "5001" };
        var removed = new MessageServiceAction { Type = MembershipEventType.Left, AffectedUserIds = ["d"], ActorUserId = "5002" };

        // Act & Assert
        MembershipEventText.Describe(joined, names).Should().Be("No name · 5001 joined");
        MembershipEventText.Describe(removed, names).Should().Be("Dan removed by No name · 5002");
    }

    [Fact]
    public void ServiceText_AnUnmatchedMember_IsSomeone_NotTheOneWhoActed()
    {
        // Arrange
        var names = new Dictionary<string, string> { ["d"] = "Dan" };
        var added = new MessageServiceAction { Type = MembershipEventType.Joined, AffectedUserIds = [""], ActorUserId = "d" };
        var removed = new MessageServiceAction { Type = MembershipEventType.Left, AffectedUserIds = [""], ActorUserId = "d" };

        // Act & Assert
        MembershipEventText.Describe(added, names).Should().Be("Someone joined — added by Dan");
        MembershipEventText.Describe(removed, names).Should().Be("Someone removed by Dan");
    }

    private static readonly Dictionary<string, string> Names = new() { ["a"] = "Ann", ["b"] = "Bob" };

    private static ConversationWindow Around(
        Message[] messages, string targetMessageId, bool withinPeriod = false, SourceData knownData = SourceData.All)
    {
        var source = new ConversationSource(
            messages, Names, new Dictionary<string, string>(), OwnerId: null, IsGroup: false, withinPeriod)
        { KnownData = knownData };
        return ConversationWindow.Around(source, targetMessageId);
    }

    private static Message[] Minutely(int count) =>
        Enumerable.Range(1, count)
            .Select(id => Msg(id.ToString(CultureInfo.InvariantCulture), id % 2 == 0 ? "a" : "b", Start.AddMinutes(id)))
            .ToArray();

    private static string[] Ids(int first, int last) =>
        Enumerable.Range(first, last - first + 1).Select(id => id.ToString(CultureInfo.InvariantCulture)).ToArray();

    private static Message Msg(string id, string from, DateTime date, string text = "hi", string? replyTo = null) =>
        TestMessages.Text(id, from, date, text, replyTo);
}
