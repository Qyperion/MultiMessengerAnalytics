using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class HighlightsTabTests
{
    [Fact]
    public void Group_Highlights_ExposeGroupSuperlatives_AndGeneralMostReacted()
    {
        // Arrange & Act
        var tab = new TestTab(BuildGroup());

        // Assert
        tab.MostActiveMember.Value.Should().Be("Ann A");
        tab.MostActiveMember.Caption.Should().Contain($"{NumberFormat.Integer(4)} messages");

        // Day two wins on distinct authors despite day one's higher message volume.
        tab.LiveliestDay.Value.Should().Be(LiveliestDay.ToString("d", CultureInfo.CurrentCulture));
        tab.LiveliestDay.Caption.Should().Contain($"{NumberFormat.Integer(3)} active members");

        tab.MostReacted!.Value.Value.Should().Be($"{NumberFormat.Integer(4)} reactions");
        tab.MostReacted!.Value.Caption.Should().Contain("Bob B");
        tab.MostReacted!.Value.Quote.Should().Be("best meme ever");
    }

    [Fact]
    public void Group_Highlights_WriteANamelessMemberAsNoNameAndItsId()
    {
        // Arrange — u1 (first, most active) and u2 (longest message, top reaction) have no name.
        var users = new List<User>
        {
            new() { Id = "u1", FirstName = string.Empty, LastName = string.Empty },
            new() { Id = "u2", FirstName = string.Empty, LastName = string.Empty },
            new() { Id = "u3", FirstName = "Cara", LastName = "C" },
        };
        var stats = new DialogAnalysisResult(
            "g", "Group", GroupMessages(withReactions: true), users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var tab = new TestTab(stats);

        // Assert
        tab.MostActiveMember.Value.Should().Be(User.NamelessDisplayName("u1"));
        tab.FirstMessage.Caption.Should().StartWith("by " + User.NamelessDisplayName("u1") + " · ");
        tab.MostReacted!.Value.Caption.Should().StartWith("by " + User.NamelessDisplayName("u2") + " · ");
        tab.LongestMessage.Caption.Should().StartWith("by " + User.NamelessDisplayName("u2") + " · ");
    }

    [Fact]
    public void Private_Highlights_StayPrivate_ButStillShowMostReacted()
    {
        // Arrange & Act
        var tab = new TestTab(BuildPrivate());

        // Assert
        tab.MostReacted!.Value.Value.Should().Be($"{NumberFormat.Integer(3)} reactions");
        tab.MostReacted!.Value.Caption.Should().Contain("Alice A");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GroupRecords_HaveASectionOfTheirOwn_InAGroupOnly(bool group)
    {
        // Arrange
        await using var host = new TabRenderHost(new ScopedAppState());

        // Act
        string markup = await host.RenderAsync(
            typeof(HighlightsTab),
            new Dictionary<string, object> { [nameof(StatisticsTabBase.Statistics)] = group ? BuildGroup() : BuildPrivate() },
            []);

        // Assert
        markup.Contains("Group records", StringComparison.Ordinal).Should().Be(group);
        markup.Contains("Most mentioned", StringComparison.Ordinal).Should().Be(group, "it is one of the section's own tiles");
    }

    [Fact]
    public void RecordsOfTheSmallHours_CarryTheStatisticsDay()
    {
        // Arrange — the whole chat runs past midnight of 6 March: 5 March while a day starts at 04:00.
        var night = new DateTime(2024, 3, 6, 1, 0, 0);
        User[] users = [new() { Id = "a", FirstName = "Ann" }, new() { Id = "b", FirstName = "Bob" }];
        var messages = new[]
        {
            TestMessages.Text("1", "a", night, "the longest message of them all"),
            TestMessages.Text("2", "b", night.AddMinutes(1), "yes"),
            TestMessages.Text("3", "a", night.AddMinutes(2), "ok"),
        };
        var tab = new TestTab(new DialogAnalysisResult("p", "Private", messages, users, new StatisticsConfiguration(), DialogKind.Private));
        var day = DateFormat.Day(new DateTime(2024, 3, 5));

        // Act & Assert
        tab.FirstMessage.Value.Should().Be(day);
        tab.LongestMessage.Caption.Should().EndWith(day);
        tab.LongestSession.Caption.Should().EndWith(day);
    }

    [Fact]
    public void Group_BusiestHourCaption_NamesPrimeTime_TheHourBeforeAndAfterThePeak()
    {
        // Arrange — the fixture's hours tie at two messages each, so the earliest, 9:00, is the peak.
        var tab = new TestTab(BuildGroup());

        // Act
        var caption = tab.BusiestHour.Caption.Replace('\u00A0', ' ').Replace("\u2060", string.Empty);

        // Assert
        tab.BusiestHour.Value.Should().Be("09:00 – 10:00");
        caption.Should().EndWith(" · prime time 08:00 – 11:00");
    }

    [Fact]
    public void Group_PrimeTime_WrapsAroundMidnight()
    {
        // Arrange
        var stats = Group(
        [
            TestMessages.Text("n1", "u1", DayOne.AddHours(23), "late"),
            TestMessages.Text("n2", "u2", DayOne.AddHours(23.5), "later"),
        ]);

        // Act
        var caption = new TestTab(stats).BusiestHour.Caption.Replace('\u00A0', ' ').Replace("\u2060", string.Empty);

        // Assert
        caption.Should().EndWith(" · prime time 22:00 – 01:00");
    }

    [Fact]
    public void Private_BusiestHourCaption_HasNoPrimeTime() =>
        new TestTab(BuildPrivate()).BusiestHour.Caption.Should().NotContain("prime time");

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Highlights_MostReactedCard_ShowsFromTwoReactions(int reactions, bool shown)
    {
        // Arrange & Act
        var tab = new TestTab(BuildPrivate(reactions));

        // Assert
        tab.MostReacted.HasValue.Should().Be(shown);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Highlights_TopEmojiCard_ShowsFromThreeUses(int uses, bool shown)
    {
        // Arrange
        var messages = Enumerable.Range(0, uses)
            .Select(index => TestMessages.Text($"e{index}", "u1", PrivateStart.AddMinutes(index), "ok 😂"))
            .ToList();

        // Act
        var tab = new TestTab(Private(messages));

        // Assert
        tab.TopEmoji?.Value.Should().Be(shown ? "😂" : null);
    }

    [Fact]
    public void Highlights_LongestCallCard_ShowsOnlyWithACompletedCall_AndLeadsToIt()
    {
        // Arrange
        var call = TestMessages.Text("c1", "u2", PrivateStart.AddMinutes(5), string.Empty);
        call.Call = new Call { Type = CallType.AudioCall, Duration = 90 };

        // Act
        var withoutCall = new TestTab(BuildPrivate());
        var withCall = new TestTab(Private([.. PrivateMessages(), call]));

        // Assert
        withoutCall.LongestCall.Should().BeNull();
        withCall.LongestCall!.Value.Value.Should().Be(DurationFormat.FromSeconds(90));
        ShouldShow(withCall.GetLongestCallTarget(), call.MessageId, "Longest call", call.Date);
        withCall.GetLongestCallLink().Should().NotBeNull();
    }

    [Fact]
    public void Highlights_LongestMonologueCard_IsLeftOut_ForSavedMessagesOnly()
    {
        // Arrange & Act
        var saved = new TestTab(Private(PrivateMessages(), dialogId: "u1"), ownerId: "u1");
        var priv = new TestTab(BuildPrivate(), ownerId: "u1");
        var group = new TestTab(BuildGroup(), ownerId: "u1");

        // Assert
        saved.LongestMonologue.Should().BeNull();
        priv.LongestMonologue.Should().NotBeNull();
        group.LongestMonologue.Should().NotBeNull();
    }

    [Fact]
    public void Highlights_MostReactedCard_IsLeftOut_WhenNoReactions()
    {
        // Arrange & Act
        var tab = new TestTab(BuildGroupWithoutReactions());

        // Assert
        tab.MostReacted.Should().BeNull();
        tab.MostActiveMember.Should().NotBe(KpiText.Missing);
        tab.LiveliestDay.Should().NotBe(KpiText.Missing);
    }

    [Fact]
    public void Private_Highlights_LinkEachRecordToItsMessage()
    {
        // Arrange & Act
        var tab = new TestTab(BuildPrivate());

        // Assert — "Read …" reads on from the start of the stretch; "Show in chat" centres the message among its neighbours.
        ShouldRead(tab.GetFirstMessageTarget(), "p1", "First message", PrivateStart);
        ShouldRead(tab.GetBiggestDayTarget(), "p1", "Biggest day", PrivateStart);
        ShouldRead(tab.GetLongestSessionTarget(), "p1", "Longest session", PrivateStart);
        ShouldShow(tab.GetLongestMessageTarget(), "p3", "Longest message", PrivateStart.AddMinutes(2));
        ShouldShow(tab.GetMostReactedTarget(), "p1", "Most reacted message", PrivateStart);

        tab.GetFirstMessageLink().Should().NotBeNull();
        tab.GetMostReactedLink().Should().NotBeNull();
    }

    [Fact]
    public void FirstMessageCard_NamesTheDayTheMessageFallsOn_NotTheClockDate()
    {
        // Arrange — 02:00 on 1 March still belongs to 29 February under the 04:00 day start.
        var lateNight = new DateTime(2024, 3, 1, 2, 0, 0);
        var stats = Private([TestMessages.Text("p1", "u1", lateNight, "hey"), TestMessages.Text("p2", "u2", lateNight.AddHours(9), "hi")]);

        // Act
        var tab = new TestTab(stats);

        // Assert
        tab.FirstMessage.Value.Should().Be(new DateTime(2024, 2, 29).ToString("d", CultureInfo.CurrentCulture));
    }

    [Fact]
    public void FollowUpRecord_SaysInOneTurnInItsCaption_AndLeadsToTheTurnsFirstMessage()
    {
        // Arrange
        var noon = new DateTime(2024, 3, 12, 12, 0, 0);
        var stats = Private(
        [
            TestMessages.Text("p1", "u1", noon),
            TestMessages.Text("p2", "u1", noon.AddHours(1.5)),
            TestMessages.Text("p3", "u1", noon.AddHours(3)),
            TestMessages.Text("p4", "u2", noon.AddHours(4)),
        ]);

        // Act
        var tab = new TestTab(stats);

        // Assert
        tab.MostFollowUps!.Value.Value.Should().Be($"{NumberFormat.Integer(2)} follow-ups");
        tab.MostFollowUps!.Value.Caption.Should().Be($"in one turn by Alice A · {noon.ToString("d", CultureInfo.CurrentCulture)}");
        tab.GetFollowUpRecordTarget()!.MessageId.Should().Be("p1");
    }

    [Fact]
    public void Highlights_MostReactedCard_HasNoLink_WhenNoReactions()
    {
        // Arrange & Act
        var tab = new TestTab(BuildGroupWithoutReactions());

        // Assert
        tab.GetMostReactedTarget().Should().BeNull();
        tab.GetMostReactedLink().Should().BeNull();
        tab.GetLongestMessageLink().Should().NotBeNull();
    }

    [Fact]
    public void ContextPanel_OpensOnALink_AndClosesOnANewAnalysis()
    {
        // Arrange
        var tab = new TestTab(BuildPrivate());
        tab.SetParameters();

        // Act
        tab.Show(tab.GetLongestMessageTarget()!);
        var opened = tab.GetContextTarget();
        tab.Reanalyze(BuildPrivate());

        // Assert
        opened!.MessageId.Should().Be("p3");
        tab.GetContextTarget().Should().BeNull("another chat or period may not hold the message the panel showed");
    }

    [Fact]
    public void ContextPanel_ClosesWhenThePageShowsAnotherTab()
    {
        // Arrange
        var tab = new TestTab(BuildPrivate());
        tab.SetParameters();
        tab.Show(tab.GetLongestMessageTarget()!);

        var flips = new StatTabFlips();
        tab.PageTabFlips = flips;
        tab.SetParameters();

        // Act
        flips.Notify();

        // Assert
        tab.GetContextTarget().Should().BeNull();
    }

    [Fact]
    public void OnThisDay_InASlice_ReadsEarlierYearsFromTheWholeHistory_AndOpensThemThere()
    {
        // Arrange
        var yearAgo = new DateTime(2023, 6, 10, 9, 0, 0);
        var sliceDay = new DateTime(2024, 6, 10, 9, 0, 0);
        var history = Private([
            TestMessages.Text("h1", "u1", yearAgo, "a year ago"),
            TestMessages.Text("h2", "u2", sliceDay, "now"),
        ]);
        var slice = Private([TestMessages.Text("h2", "u2", sliceDay, "now")]);
        var tab = new TestTab(slice) { PageWholeHistory = history };
        tab.SetParameters();

        // Act
        var row = tab.GetOnThisDayRows().Should().ContainSingle().Subject;
        tab.ShowOnThisDay(row.Target!);
        var opened = tab.GetOnThisDayTarget();
        tab.Reanalyze(Private([TestMessages.Text("h2", "u2", sliceDay, "now")]));

        // Assert
        row.Year.Should().Be(2023);
        row.Lines.Should().ContainSingle().Which.Should().Be(new HighlightsTabComponent.OnThisDayLine("Alice A", "a year ago"));
        tab.GetOnThisDayNote().Should().Contain("in the whole history before the period's last active day");
        opened!.MessageId.Should().Be("h1");
        tab.GetWholeHistorySource().Messages.Should().HaveCount(2, "the slice's own panel holds no earlier year");
        tab.GetOnThisDayTarget().Should().BeNull();
    }

    [Fact]
    public void OnThisDay_OverTheWholeHistory_ReadsTheAnalysisItself()
    {
        // Arrange
        var history = Private([
            TestMessages.Text("h1", "u1", new DateTime(2023, 6, 10, 9, 0, 0), "a year ago"),
            TestMessages.Text("h2", "u2", new DateTime(2024, 6, 10, 9, 0, 0), "now"),
        ]);
        var tab = new TestTab(history) { PageWholeHistory = history };
        tab.SetParameters();

        // Assert
        tab.GetOnThisDayRows().Should().ContainSingle().Which.Year.Should().Be(2023);
        tab.GetOnThisDayNote().Should().Contain("before the chat's last active day");
        tab.GetWholeHistorySource().WithinPeriod.Should().BeFalse();
    }

    [Theory]
    [InlineData(true, "2 members")]
    [InlineData(false, "Both")]
    public void OnThisDay_NamesARunOfIdenticalShortMessagesByItsAuthors(bool group, string name)
    {
        // Arrange
        var day = new DateTime(2023, 1, 5, 9, 0, 0);
        List<Message> messages =
        [
            TestMessages.Text("r1", "u1", day, "+"),
            TestMessages.Text("r2", "u2", day.AddMinutes(1), "+"),
            TestMessages.Text("r3", "u1", day.AddYears(1), "hi"),
        ];
        var tab = new TestTab(group ? Group(messages) : Private(messages));
        tab.SetParameters();

        // Assert
        tab.GetOnThisDayRows().Should().ContainSingle()
            .Which.Lines.Should().ContainSingle().Which.Name.Should().Be(name);
    }

    [Fact]
    public void PinTile_ShowsTheLatestPin_WithItsAuthorCountAndMessage()
    {
        // Arrange
        var messages = PrivateMessages();
        messages.Add(PinLine("pin1", PrivateStart.AddMinutes(3), "u2", "p3"));
        messages.Add(PinLine("pin2", PrivateStart.AddDays(1), "u1", "p1"));
        var tab = new TestTab(Private(messages));

        // Assert
        tab.LatestPin.Should().Be(new KpiText(DateFormat.Day(new DateTime(2024, 3, 2)), "by Alice A · 2 pins in all", "hey there"));
        tab.GetPinTarget()!.MessageId.Should().Be("p1");
    }

    [Fact]
    public void PinTile_ForAPinOfAnUnloadedMessage_SaysSo_AndOpensNothing()
    {
        // Arrange
        var messages = PrivateMessages();
        messages.Add(PinLine("pin1", PrivateStart.AddMinutes(3), actor: null, target: "gone"));
        var tab = new TestTab(Private(messages));

        // Assert
        tab.LatestPin!.Value.Caption.Should().Be("the message is not in the loaded history");
        tab.LatestPin!.Value.Quote.Should().BeNull("a sentence of the app is no quote");
        tab.GetPinTarget().Should().BeNull();
    }

    [Fact]
    public void PinTile_InAPeriod_ShowsAPinnedMessageOlderThanThePeriod_FromTheWholeHistory()
    {
        // Arrange — "p1" was written in March 2024 and pinned in January 2025, the shown year.
        var messages = PrivateMessages();
        var pinnedOn = new DateTime(2025, 1, 5, 9, 0, 0);
        messages.Add(PinLine("pin1", pinnedOn, "u1", "p1"));
        messages.Add(TestMessages.Text("p9", "u1", pinnedOn.AddHours(1), "see the pin"));
        var history = Private(messages);
        var slice = Private([.. messages.Where(message => message.Date.Year == 2025)]);
        var tab = new TestTab(slice) { PageWholeHistory = history };

        // Assert
        tab.LatestPin!.Value.Caption.Should().Be("by Alice A");
        tab.LatestPin!.Value.Quote.Should().Be("hey there");
        tab.GetPinTarget()!.MessageId.Should().Be("p1");
        tab.GetWholeHistorySource().Messages.Should().Contain(message => message.MessageId == "p1");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhoActedWithoutWriting_GoesByTheirRosterName_InTheTilesTheEventsAndThePanel(bool inAPeriod)
    {
        // Arrange — in 2025 Bob writes; Vera, who never wrote, pins, and Ann, who wrote in 2024 only, unsends.
        var messages = PrivateMessages();
        var day = new DateTime(2025, 1, 5, 9, 0, 0);
        messages.Add(PinLine("pin1", day, "vera", "p1"));
        messages.Add(UnsentLine("x1", day.AddMinutes(1), "u1"));
        messages.Add(TestMessages.Text("p9", "u2", day.AddHours(1), "see the pin"));
        var history = Group(messages);
        var shown = inAPeriod ? Group([.. messages.Where(message => message.Date.Year == 2025)]) : history;
        var tab = new TestTab(shown) { PageWholeHistory = history };
        tab.UseRoster(new DtoUser { Id = "vera", FirstName = "Vera", LastName = "Stone" });

        // Act
        var panel = tab.GetContextSource();

        // Assert
        tab.LatestPin!.Value.Caption.Should().StartWith("by Vera Stone");
        tab.GetChatEventRows().Single(row => row.Event == "Deleted for everyone").TopActor.Should().Be("Ann A · 1");
        panel.NameOf("vera").Should().Be("Vera Stone");
        panel.NameOf("u1").Should().Be("Ann A");
    }

    [Fact]
    public void ChatEvents_NameSomeoneOutsideTheRoster_WhoIsStillNoMember()
    {
        // Arrange
        var messages = PrivateMessages();
        messages.Add(UnsentLine("x1", PrivateStart.AddMinutes(3), "vera"));
        var tab = new TestTab(Group(messages));

        // Act
        tab.UseRoster([], outside: [new DtoUser { Id = "vera", FirstName = "Vera", LastName = "Stone" }]);

        // Assert
        tab.GetChatEventRows().Should().ContainSingle().Which.TopActor.Should().Be("Vera Stone · 1");
        tab.GetRosterUsers().Should().BeEmpty();
    }

    [Fact]
    public void PinTile_IsLeftOut_WithoutPinLines() =>
        new TestTab(BuildPrivate()).LatestPin.Should().BeNull();

    [Fact]
    public void ChatEvents_NameMessagesDeletedForEveryone_ByWhoDeletedThem_AsNoOnesMessages()
    {
        // Arrange
        var messages = PrivateMessages();
        messages.Add(UnsentLine("x1", PrivateStart.AddMinutes(3), "u2"));
        messages.Add(UnsentLine("x2", PrivateStart.AddMinutes(4), "u2"));
        var stats = Private(messages);

        // Act
        var row = new TestTab(stats).GetChatEventRows().Should().ContainSingle().Subject;

        // Assert
        row.Should().BeEquivalentTo(
            new { Event = "Deleted for everyone", Count = 2, TopActorUserId = "u2", TopActor = "Bob B · 2" }, options => options.ExcludingMissingMembers());
        stats.AuthoredMessagesCount.Should().Be(3);
    }

    private static Message UnsentLine(string id, DateTime date, string actor) => new()
    {
        MessageId = id,
        Date = date,
        ServiceEvent = new MessageServiceEvent { Kind = ServiceEventKind.MessageUnsent, ActorUserId = actor },
    };

    private static Message PinLine(string id, DateTime date, string? actor, string target) => new()
    {
        MessageId = id,
        Date = date,
        ServiceEvent = new MessageServiceEvent { Kind = ServiceEventKind.Pinned, ActorUserId = actor, TargetMessageId = target },
    };

    private static void ShouldRead(ConversationTarget? target, string messageId, string heading, DateTime sent)
    {
        ShouldOpen(target, messageId, heading, sent);
        target!.Alignment.Should().Be(ScrollAlignment.Start);
        target.After.Should().BeGreaterThan(target.Before);
    }

    private static void ShouldShow(ConversationTarget? target, string messageId, string heading, DateTime sent)
    {
        ShouldOpen(target, messageId, heading, sent);
        target!.Alignment.Should().Be(ScrollAlignment.Center);
        target.After.Should().Be(target.Before);
    }

    private static void ShouldOpen(ConversationTarget? target, string messageId, string heading, DateTime sent)
    {
        target.Should().NotBeNull();
        target!.MessageId.Should().Be(messageId);
        target.Title.Should().Be($"{heading} · {ConversationLabels.Moment(sent)}");
    }

    private static readonly DateTime DayOne = new(2024, 2, 1);
    private static readonly DateTime PrivateStart = new(2024, 3, 1, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime LiveliestDay = new(2024, 2, 2);

    // Three members: u1 is the most prolific; day two is the liveliest (3 distinct authors); Bob draws the top reaction.
    private static DialogAnalysisResult BuildGroup() => Group(GroupMessages(withReactions: true));

    private static DialogAnalysisResult BuildGroupWithoutReactions() => Group(GroupMessages(withReactions: false));

    private static List<Message> GroupMessages(bool withReactions)
    {
        var messages = new List<Message>
        {
            TestMessages.Text("a1", "u1", DayOne.AddHours(9), "morning all"),
            TestMessages.Text("a2", "u1", DayOne.AddHours(10), "anyone around"),
            TestMessages.Text("a3", "u1", DayOne.AddHours(11), "guess not"),
            TestMessages.Text("b1", "u1", LiveliestDay.AddHours(9), "back again"),
            TestMessages.Text("b2", "u2", LiveliestDay.AddHours(10), "best meme ever",
                reactions: withReactions ? [React("👍", 4)] : null),
            TestMessages.Text("b3", "u3", LiveliestDay.AddHours(11), "lol nice"),
        };
        return messages;
    }

    private static DialogAnalysisResult Group(List<Message> messages)
    {
        var users = new List<User>
        {
            new() { Id = "u1", FirstName = "Ann", LastName = "A" },
            new() { Id = "u2", FirstName = "Bob", LastName = "B" },
            new() { Id = "u3", FirstName = "Cara", LastName = "C" },
        };
        return new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);
    }

    private static DialogAnalysisResult BuildPrivate(int topReactions = 3) => Private(PrivateMessages(topReactions));

    private static List<Message> PrivateMessages(int topReactions = 3) =>
    [
        TestMessages.Text("p1", "u1", PrivateStart, "hey there", reactions: [React("❤️", topReactions)]),
        TestMessages.Text("p2", "u2", PrivateStart.AddMinutes(1), "hi"),
        TestMessages.Text("p3", "u1", PrivateStart.AddMinutes(2), "how are you doing"),
    ];

    private static DialogAnalysisResult Private(List<Message> messages, string dialogId = "p")
    {
        return Analyses.PrivateChat(dialogId, "Private", messages, TestUsers.AliceAndBob());
    }

    private sealed class TestTab : HighlightsTabComponent
    {
        public TestTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public TestTab(DialogAnalysisResult stats, string ownerId) : this(stats) =>
            AppState = new ScopedAppState { User = new DtoUser { Id = ownerId } };

        public new KpiText FirstMessage => base.FirstMessage;
        public new KpiText BusiestHour => base.BusiestHour;
        public new KpiText LongestMessage => base.LongestMessage;
        public new KpiText? TopEmoji => base.TopEmoji;
        public new KpiText LongestSession => base.LongestSession;
        public new KpiText? LongestMonologue => base.LongestMonologue;
        public new KpiText? MostFollowUps => base.MostFollowUps;
        public new KpiText? LongestCall => base.LongestCall;
        public new KpiText? MostReacted => base.MostReacted;
        public new KpiText MostActiveMember => base.MostActiveMember;
        public new KpiText LiveliestDay => base.LiveliestDay;
        public new KpiText? LatestPin => base.LatestPin;

        public ConversationTarget? GetFirstMessageTarget() => FirstMessageTarget;
        public ConversationTarget? GetBiggestDayTarget() => BiggestDayTarget;
        public ConversationTarget? GetLongestMessageTarget() => LongestMessageTarget;
        public ConversationTarget? GetLongestSessionTarget() => LongestSessionTarget;
        public ConversationTarget? GetMostReactedTarget() => MostReactedTarget;
        public ConversationTarget? GetLongestCallTarget() => LongestCallTarget;
        public ConversationTarget? GetFollowUpRecordTarget() => FollowUpRecordTarget;

        public RenderFragment? GetFirstMessageLink() => FirstMessageLink;
        public RenderFragment? GetLongestMessageLink() => LongestMessageLink;
        public RenderFragment? GetMostReactedLink() => MostReactedLink;
        public RenderFragment? GetLongestCallLink() => LongestCallLink;

        public ConversationTarget? GetPinTarget() => PinTarget;

        public IReadOnlyList<ChatEventRow> GetChatEventRows() => ChatEventRows;

        public IReadOnlyList<OnThisDayRow> GetOnThisDayRows() => OnThisDayRows;
        public string GetOnThisDayNote() => OnThisDayNote;
        public ConversationSource GetWholeHistorySource() => WholeHistorySource;
        public ConversationSource GetContextSource() => ContextSource;

        public void UseRoster(params DtoUser[] users) => UseRoster(users, outside: []);

        public void UseRoster(DtoUser[] users, DtoUser[] outside) =>
            AppState.Residency.PublishStatistics(Statistics.TargetDialogId, Statistics, new DtoChatRoster { Users = users }, outside);

        public IReadOnlyCollection<DtoUser> GetRosterUsers() => RosterUsers;

        public ConversationTarget? GetOnThisDayTarget() => WholeHistoryPanel.Target;
        public void ShowOnThisDay(ConversationTarget target) => WholeHistoryPanel.Show(target);

        public ConversationTarget? GetContextTarget() => ContextPanel.Target;
        public void Show(ConversationTarget target) => ContextPanel.Show(target);
        public void SetParameters() => OnParametersSet();

        public void Reanalyze(DialogAnalysisResult stats)
        {
            Statistics = stats;
            OnParametersSet();
        }
    }
}
