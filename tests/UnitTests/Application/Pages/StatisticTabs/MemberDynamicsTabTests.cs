using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;
using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class MemberDynamicsTabTests
{
    [Fact]
    public void GroupWithMembershipEvents_ProjectsGrowthNewcomersAndRecency()
    {
        // Arrange & Act
        var tab = BuildTab(Analyses.Group(14, membershipEvents: true));

        // Assert
        tab.HasGrowth.Should().BeTrue();
        tab.JoinedCount.Should().Be(2);
        tab.LeftCount.Should().Be(1);
        // Two joins on distinct days plus one leave — the rename is dropped from the curve.
        tab.GrowthCurve.Should().HaveCount(3);
        tab.GrowthCurve[^1].Cumulative.Should().Be(1);
        tab.GrowthCurve.Select(point => point.Date).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();

        tab.HasNewcomers.Should().BeTrue();
        tab.Newcomers.Should().HaveCount(2);
        tab.Newcomers.Should().OnlyContain(newcomer => newcomer.SpokeUp);
        tab.Newcomers.Select(newcomer => newcomer.JoinDate).Should().BeInDescendingOrder();
        tab.NewcomerSummary.Should().StartWith("All 2 newcomers have posted; ").And.EndWith(" got a reply to their first message.");

        tab.RecencySlices.Should().OnlyContain(slice => slice.Count > 0);
        tab.RecencySlices.Should().Contain(slice => slice.Label == "Active");
    }

    [Fact]
    public void AJoinOfTwo_CountsTwoJoins_AsTheCurveRisesByTwo()
    {
        // Arrange
        var start = new DateTime(2023, 1, 10, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "a", start),
            TestMessages.Service("m2", start.AddDays(1), new MessageServiceAction
            {
                Type = MembershipEventType.Joined, AffectedUserIds = ["b", "c"], ActorUserId = "a",
            }),
            TestMessages.Service("m3", start.AddDays(3), new MessageServiceAction
            {
                Type = MembershipEventType.Left, AffectedUserIds = ["c"], ActorUserId = "c",
            }),
            TestMessages.Text("m4", "b", start.AddDays(4)),
        };
        User[] users = [new() { Id = "a", FirstName = "A" }, new() { Id = "b", FirstName = "B" }, new() { Id = "c", FirstName = "C" }];
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var tab = BuildTab(stats);

        // Assert
        tab.GrowthCurve[0].Cumulative.Should().Be(2);
        tab.JoinedCount.Should().Be(2);
        tab.LeftCount.Should().Be(1);
        tab.GrowthCurve[^1].Cumulative.Should().Be(tab.JoinedCount - tab.LeftCount);
    }

    [Fact]
    public void NewcomersDays_AreStatisticsDays_WhileTheTimeToTheFirstMessageIsMeasuredByTheClock()
    {
        // Arrange — joined at 23:30 on the 11th, spoke up at 01:30: still the same day when a day starts at 04:00.
        var joined = new DateTime(2023, 1, 11, 23, 30, 0);
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "a", joined.AddDays(-1)),
            TestMessages.Service("m2", joined, new MessageServiceAction
            {
                Type = MembershipEventType.Joined, AffectedUserIds = ["b"], ActorUserId = "a",
            }),
            TestMessages.Text("m3", "b", joined.AddHours(2)),
            TestMessages.Service("m4", joined.AddDays(1).AddHours(3), new MessageServiceAction
            {
                Type = MembershipEventType.Joined, AffectedUserIds = ["c"], ActorUserId = "a",
            }),
            TestMessages.Text("m5", "c", joined.AddDays(3)),
        };
        User[] users = [new() { Id = "a", FirstName = "A" }, new() { Id = "b", FirstName = "B" }, new() { Id = "c", FirstName = "C" }];

        // Act
        var tab = BuildTab(new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group));

        // Assert
        var spokeAtNight = tab.Newcomers.Single(row => row.UserId == "b");
        spokeAtNight.JoinDate.Should().Be(new DateTime(2023, 1, 11));
        spokeAtNight.FirstMessage.Should().Be(new DateTime(2023, 1, 11));
        spokeAtNight.TimeToFirst.Should().Be("2h");
        tab.Newcomers.Single(row => row.UserId == "c").JoinDate.Should().Be(new DateTime(2023, 1, 12));
    }

    [Fact]
    public void TimeToTheFirstMessage_WithinTheMinuteOfTheJoin_IsUnderAMinute_WhereTheSourceTellsNoSeconds()
    {
        // Arrange
        var joined = new DateTime(2023, 1, 11, 12, 30, 0);
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "a", joined.AddDays(-1)),
            TestMessages.Service("m2", joined, new MessageServiceAction
            {
                Type = MembershipEventType.Joined, AffectedUserIds = ["b"], ActorUserId = "a",
            }),
            TestMessages.Text("m3", "b", joined),
        };
        var stats = new DialogAnalysisResult(
            "g", "Group", messages, TestUsers.Named("a", "b"), new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var tab = BuildTab(stats.ToldOnly(ProviderSets.AllData & ~ProviderData.Seconds));

        // Assert
        tab.Newcomers.Single(row => row.UserId == "b").TimeToFirst.Should().Be("<1m");
    }

    [Fact]
    public void RosterJoinBeforeTheLoadedHistory_ShowsNoTimeToFirstMessage()
    {
        // Arrange — the history starts on day 10; "early" and "quiet" joined on day 0 (roster only), "late" on day 12.
        var start = new DateTime(2023, 1, 10, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "early", start),
            TestMessages.Text("m2", "late", start.AddDays(2).AddHours(3)),
        };
        User[] users = [new() { Id = "early", FirstName = "Early" }, new() { Id = "late", FirstName = "Late" }];
        ChatMember[] roster =
        [
            new("early", start.AddDays(-10), null, ChatMemberRank.Member),
            new("quiet", start.AddDays(-10), null, ChatMemberRank.Member),
            new("late", start.AddDays(2), null, ChatMemberRank.Member),
        ];
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group, roster);

        // Act
        var tab = BuildTab(stats);

        // Assert
        var early = tab.Newcomers.Single(row => row.UserId == "early");
        early.JoinedBeforeHistory.Should().BeTrue();
        early.TimeToFirst.Should().Be("—");
        early.FirstMessage.Should().Be(start.Date);
        early.GotReplyMark.Should().Be("—");
        early.MessagesInWindowText.Should().Be("—");
        tab.NoFirstMessageText(tab.Newcomers.Single(row => row.UserId == "quiet")).Should().Be("—");

        var late = tab.Newcomers.Single(row => row.UserId == "late");
        late.JoinedBeforeHistory.Should().BeFalse();
        late.TimeToFirst.Should().Be("3h");
        late.GotReplyMark.Should().Be("✗");
    }

    [Fact]
    public void ANewcomerWhoNeverPosted_IsListedByTheRosterName_AndCountedInTheSummary()
    {
        // Arrange
        var start = new DateTime(2023, 1, 10, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message> { TestMessages.Text("m1", "a", start), TestMessages.Text("m2", "a", start.AddDays(5)) };
        User[] users = [new() { Id = "a", FirstName = "A" }];
        ChatMember[] roster =
        [
            new("a", start.AddDays(-1), null, ChatMemberRank.Member),
            new("silent", start.AddDays(2), null, ChatMemberRank.Member),
        ];
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group, roster);
        var tab = BuildTab(stats);
        tab.UseRoster(new DtoChatRoster
        {
            Users = [new DtoUser { Id = "a", FirstName = "A" }, new DtoUser { Id = "silent", FirstName = "Quiet", LastName = "One" }],
        });

        // Act
        var silent = tab.Newcomers.Single(row => row.UserId == "silent");

        // Assert
        silent.Name.Should().Be("Quiet One");
        silent.SpokeUp.Should().BeFalse();
        silent.GotReplyMark.Should().Be("—");
        tab.NewcomerSummary.Should().Be(
            "The newcomer has not posted yet. 1 more joined before the loaded history begins, so their first days are not in it.");
    }

    [Fact]
    public void InAPeriod_OnlyItsOwnNewcomersAreListed_AndNoneIsSaidToHaveNeverSpoken()
    {
        // Arrange — "a" joined in 2023, "silent" in the shown 2024.
        var start = new DateTime(2024, 1, 10, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message> { TestMessages.Text("m1", "a", start), TestMessages.Text("m2", "a", start.AddDays(5)) };
        User[] users = [new() { Id = "a", FirstName = "A" }];
        ChatMember[] roster =
        [
            new("a", start.AddYears(-1), null, ChatMemberRank.Member),
            new("silent", start.AddDays(2), null, ChatMemberRank.Member),
        ];
        var slice = new DialogAnalysisResult(
            "g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group, roster,
            window: new TimePeriod(new DateTime(2024, 1, 1), new DateTime(2024, 12, 31)));

        // Act
        var tab = BuildTab(slice, new ShownPeriod(AnalysisPeriod.OfYear(2024), new DateOnly(2026, 10, 28)));

        // Assert
        var newcomer = tab.Newcomers.Should().ContainSingle().Subject;
        newcomer.UserId.Should().Be("silent");
        tab.NoFirstMessageText(newcomer).Should().Be("none in 2024");
        tab.NewcomerSummary.Should().Be("The newcomer posted nothing in 2024.");
    }

    [Fact]
    public void TheSummary_CountsPeople_NotJoins_AndLeavesOutTheFounders()
    {
        // Arrange — "a" creates the group with "b"; "c" joins, leaves and comes back.
        var start = new DateTime(2023, 1, 10, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            TestMessages.Service("s1", start, new MessageServiceAction
            {
                Type = MembershipEventType.Joined, AffectedUserIds = ["a", "b"], ActorUserId = "a",
            }),
            TestMessages.Text("m1", "a", start.AddHours(1)),
            TestMessages.Service("s2", start.AddDays(2), new MessageServiceAction
            {
                Type = MembershipEventType.Joined, AffectedUserIds = ["c"], ActorUserId = "c",
            }),
            TestMessages.Text("m2", "c", start.AddDays(2).AddHours(1)),
            TestMessages.Service("s3", start.AddDays(3), new MessageServiceAction
            {
                Type = MembershipEventType.Left, AffectedUserIds = ["c"], ActorUserId = "c",
            }),
            TestMessages.Service("s4", start.AddDays(4), new MessageServiceAction
            {
                Type = MembershipEventType.Joined, AffectedUserIds = ["c"], ActorUserId = "c",
            }),
            TestMessages.Text("m3", "c", start.AddDays(4).AddHours(1)),
        };
        User[] users = [new() { Id = "a", FirstName = "A" }, new() { Id = "b", FirstName = "B" }, new() { Id = "c", FirstName = "C" }];
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var tab = BuildTab(stats);

        // Assert
        tab.Newcomers.Select(row => row.UserId).Should().Equal("c", "c");
        tab.NewcomerSummary.Should().Be("The newcomer has posted but got no reply to their first message.");
    }

    [Theory]
    [InlineData(true, "1 of 2 newcomers has posted and got a reply to their first message.")]
    [InlineData(false, "1 of 2 newcomers has posted but got no reply to their first message.")]
    public void TheSummary_OfOneNewcomerWhoPosted_SpeaksOfThatOnePerson(bool gotReply, string expected)
    {
        // Arrange — "b" and "c" join the group of "a", and only "b" writes.
        var start = new DateTime(2023, 1, 10, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "a", start),
            TestMessages.Service("s1", start.AddDays(1), new MessageServiceAction
            {
                Type = MembershipEventType.Joined, AffectedUserIds = ["b", "c"], ActorUserId = "a",
            }),
            TestMessages.Text("m2", "b", start.AddDays(2)),
            TestMessages.Text("m3", "a", start.AddDays(2).AddHours(1), "hello there", gotReply ? "m2" : null),
        };
        ChatMember[] roster = [.. "abc".Select(id => new ChatMember(id.ToString(), null, null, ChatMemberRank.Member))];
        var stats = new DialogAnalysisResult(
            "g", "Group", messages, TestUsers.Named("a", "b"), new StatisticsConfiguration(), DialogKind.Group, roster);

        // Act & Assert
        BuildTab(stats).NewcomerSummary.Should().Be(expected);
    }

    [Fact]
    public void AGroupWhoseOnlyJoinsAreItsCreation_HasNoNewcomers_AndSaysSo()
    {
        // Arrange
        var start = new DateTime(2023, 1, 10, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            TestMessages.Service("s1", start, new MessageServiceAction
            {
                Type = MembershipEventType.Joined, AffectedUserIds = ["a", "b"], ActorUserId = "a",
            }),
            TestMessages.Text("m1", "b", start.AddHours(1)),
        };
        User[] users = [new() { Id = "a", FirstName = "A" }, new() { Id = "b", FirstName = "B" }];
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var tab = BuildTab(stats);

        // Assert
        tab.HasNewcomers.Should().BeFalse();
        tab.NoNewcomersText.Should().Be("No one is recorded joining after the group was created, so there are no newcomers to track.");
    }

    [Theory]
    [InlineData(true, true, "✓")]
    [InlineData(true, false, "✗")]
    [InlineData(false, false, "—")]
    public void GotReplyMark_LeavesTheDashForANewcomerWhoNeverPosted(bool spokeUp, bool gotReply, string expected)
    {
        // Arrange
        var row = new MemberDynamicsTabComponent.NewcomerRow(
            1, "u", "U", new DateTime(2023, 1, 1), FirstMessage: null, "—", JoinedBeforeHistory: false, gotReply, 0, spokeUp);

        // Act & Assert
        row.GotReplyMark.Should().Be(expected);
    }

    [Fact]
    public void GroupWithoutServiceEvents_HasRecencyButNoGrowthOrNewcomers()
    {
        // Arrange & Act
        var tab = BuildTab(Analyses.Group(8));

        // Assert
        tab.HasGrowth.Should().BeFalse();
        tab.HasNewcomers.Should().BeFalse();
        tab.RecencySlices.Should().NotBeEmpty();
    }

    [Fact]
    public void QuietDays_OfAGroupThatFellSilent_NameTheDayTheyAreCountedTo()
    {
        // Arrange
        var lastMessage = new DateTime(2022, 3, 14, 18, 0, 0, DateTimeKind.Utc);
        var tab = BuildTab(TwoMemberGroup(lastMessage), ShownPeriod.AllTimeAsOf(new DateOnly(2026, 10, 28)));

        // Act & Assert
        tab.QuietDaysCountedTo.Should().Be(
            $"Counted up to the group's last message, {new DateTime(2022, 3, 14).ToString("d", CultureInfo.CurrentCulture)}.");
    }

    [Fact]
    public void QuietDays_OfAGroupThatFellSilent_AreNotCountedToALaterLeave()
    {
        // Arrange — the last message stands in March 2019, a member leaves in August 2021.
        var lastMessage = new DateTime(2019, 3, 14, 18, 0, 0, DateTimeKind.Utc);
        var leave = new DateTime(2021, 8, 1, 12, 0, 0, DateTimeKind.Utc);
        var tab = BuildTab(
            TwoMemberGroup(lastMessage, TestMessages.Service("s3", leave, new MessageServiceAction
            {
                Type = MembershipEventType.Left,
                AffectedUserIds = ["a"],
                ActorUserId = "a",
            })),
            ShownPeriod.AllTimeAsOf(new DateOnly(2026, 10, 28)));

        // Act & Assert
        tab.QuietDaysCountedTo.Should().Be(
            $"Counted up to the group's last message, {new DateTime(2019, 3, 14).ToString("d", CultureInfo.CurrentCulture)}.");
        tab.QuietMembers.Should().ContainSingle().Which.DaysQuiet.Should().Be(200);
        tab.GrowthCurve.Should().ContainSingle("the count changed last after every message").Which.Date.Should().Be(leave.Date);
    }

    [Fact]
    public void QuietDays_InAPeriod_AreCountedToItsLastMessage()
    {
        // Arrange
        var lastMessage = new DateTime(2021, 12, 28, 18, 0, 0, DateTimeKind.Utc);
        var tab = BuildTab(TwoMemberGroup(lastMessage), new ShownPeriod(AnalysisPeriod.OfYear(2021), new DateOnly(2026, 10, 28)));

        // Act & Assert
        tab.QuietDaysCountedTo.Should().StartWith("Counted up to the group's last message in 2021, ");
    }

    [Fact]
    public void QuietDays_OfAGroupThatWroteToday_NeedNoNote_AndTodayStartsAtTheDayStart()
    {
        // Arrange — 02:00 still belongs to the day before under the default 04:00 day start.
        var lastMessage = new DateTime(2026, 10, 28, 2, 0, 0, DateTimeKind.Utc);
        var tab = BuildTab(TwoMemberGroup(lastMessage), ShownPeriod.AllTimeAsOf(new DateOnly(2026, 10, 27)));

        // Act & Assert
        tab.QuietDaysCountedTo.Should().BeNull();
    }

    [Fact]
    public void AnAuthorNoLongerInTheGroup_IsLeft_NotDormant_AndTheAuthorSlicesAddUpToTheAuthors()
    {
        // Arrange — "c" wrote long ago and is no longer a member; "d" is a member who never wrote.
        var tab = BuildTab(ThreeAuthorGroup());
        tab.UseRoster(new DtoChatRoster
        {
            Users = [new DtoUser { Id = "a", FirstName = "A" }, new DtoUser { Id = "b", FirstName = "B" }, new DtoUser { Id = "d", FirstName = "D" }],
        });

        // Act
        var quiet = tab.QuietMembers.Should().ContainSingle().Subject;

        // Assert
        quiet.UserId.Should().Be("c");
        quiet.Status.Should().Be("Left");
        tab.RecencySlices.Select(slice => (slice.Label, slice.Count)).Should().Equal(("Active", 2), ("Left", 1), ("Silent", 1));
        tab.RecencySlices.Where(slice => slice.Label != "Silent").Sum(slice => slice.Count).Should().Be(3);
        tab.RecencyTotalLabel.Should().Be("People");
    }

    [Theory]
    [InlineData(true, 1, "Members")]
    [InlineData(false, 0, "Authors")]
    public void SomeoneAddedWhoNeverWrote_IsSilent_OnlyWhereTheSourceTellsTheMemberList(bool tellsRoster, int silent, string totalLabel)
    {
        // Arrange — an export holds as its roster whoever wrote or was added; "d" was added and wrote nothing.
        var known = tellsRoster ? ProviderSets.AllData : ProviderSets.AllData & ~(ProviderData.Roster | ProviderData.RosterJoins);
        var tab = BuildTab(ThreeAuthorGroup().ToldOnly(known));
        tab.UseRoster(new DtoChatRoster
        {
            Users = [.. "abcd".Select(id => new DtoUser { Id = id.ToString(), FirstName = id.ToString().ToUpperInvariant() })],
        });

        // Act & Assert
        tab.RecencySlices.Where(slice => slice.Label == "Silent").Sum(slice => slice.Count).Should().Be(silent);
        tab.RecencyTotalLabel.Should().Be(totalLabel);
    }

    [Fact]
    public void AnAuthorTheUsersStillNameButTheParticipantsDoNot_IsLeft()
    {
        // Arrange — "c" invited someone and left: the users name the inviter, the participants list only the members.
        var tab = BuildTab(ThreeAuthorGroup());
        tab.UseRoster(new DtoChatRoster
        {
            Users = [new DtoUser { Id = "a" }, new DtoUser { Id = "b" }, new DtoUser { Id = "c" }],
            Participants = [new DtoChatParticipant { UserId = "a" }, new DtoChatParticipant { UserId = "b", InviterUserId = "c" }],
        });

        // Act & Assert
        tab.QuietMembers.Should().ContainSingle().Which.Status.Should().Be("Left");
        tab.RecencySlices.Select(slice => (slice.Label, slice.Count)).Should().Equal(("Active", 2), ("Left", 1));
    }

    [Fact]
    public void AnInviterWhoLeftAndNeverWrote_IsNoSilentMember_WhileAMemberWhoNeverWroteIs()
    {
        // Arrange — "e" invited "b" and left: the users name both "d" and "e", the participants only the member "d".
        var tab = BuildTab(ThreeAuthorGroup());
        tab.UseRoster(new DtoChatRoster
        {
            Users = [.. "abcde".Select(id => new DtoUser { Id = id.ToString() })],
            Participants =
            [
                new DtoChatParticipant { UserId = "a" }, new DtoChatParticipant { UserId = "b", InviterUserId = "e" },
                new DtoChatParticipant { UserId = "c" }, new DtoChatParticipant { UserId = "d" },
            ],
        });

        // Act & Assert
        tab.RecencySlices.Select(slice => (slice.Label, slice.Count)).Should().Equal(("Active", 2), ("Dormant", 1), ("Silent", 1));
        tab.RecencyTotalLabel.Should().Be("Members");
    }

    [Fact]
    public void WithoutAMemberList_AnAuthorLongQuiet_IsDormant()
    {
        // Arrange & Act
        var tab = BuildTab(ThreeAuthorGroup());

        // Assert
        tab.QuietMembers.Should().ContainSingle().Which.Status.Should().Be("Dormant");
        tab.RecencySlices.Select(slice => (slice.Label, slice.Count)).Should().Equal(("Active", 2), ("Dormant", 1));
        tab.RecencyTotalLabel.Should().Be("Authors");
    }

    [Fact]
    public void EveryoneActive_InAGroupThatFellSilent_NamesTheDayItIsCountedTo()
    {
        // Arrange
        var lastMessage = new DateTime(2022, 3, 14, 18, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "a", lastMessage.AddHours(-2)),
            TestMessages.Text("m2", "b", lastMessage),
        };
        User[] users = [new() { Id = "a", FirstName = "A" }, new() { Id = "b", FirstName = "B" }];
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);
        var tab = BuildTab(stats, ShownPeriod.AllTimeAsOf(new DateOnly(2026, 10, 28)));

        // Act & Assert
        tab.HasQuietMembers.Should().BeFalse();
        tab.EveryoneActiveText.Should().Be(
            $"As of the group's last message, {new DateTime(2022, 3, 14).ToString("d", CultureInfo.CurrentCulture)}, " +
            "everyone who posted is still active — nobody has faded or gone dormant.");
    }

    [Fact]
    public async Task ASilentMemberWhoJoinedTwiceInADay_IsARowForEachJoin()
    {
        // Arrange
        var day = new DateTime(2023, 3, 4, 9, 0, 0, DateTimeKind.Utc);
        Message[] messages =
        [
            TestMessages.Text("m1", "a", day.AddDays(-2)),
            MembershipLine("s1", day, MembershipEventType.Joined, "zoe"),
            MembershipLine("s2", day.AddHours(1), MembershipEventType.Left, "zoe"),
            MembershipLine("s3", day.AddHours(2), MembershipEventType.Joined, "zoe"),
            TestMessages.Text("m2", "a", day.AddDays(1)),
        ];
        var stats = new DialogAnalysisResult(
            "g", "Group", messages, [new User { Id = "a", FirstName = "A" }], new StatisticsConfiguration(), DialogKind.Group,
            [new ChatMember("a", null, null, ChatMemberRank.Member), new ChatMember("zoe", null, null, ChatMemberRank.Member)]);
        await using var host = new TabRenderHost(new ScopedAppState());

        // Act
        var markup = await host.RenderAsync(
            typeof(MemberDynamicsTab), new Dictionary<string, object> { [nameof(StatisticsTabBase.Statistics)] = stats }, []);

        // Assert
        Regex.Count(markup, "never spoke").Should().Be(2);
    }

    private static Message MembershipLine(string id, DateTime at, MembershipEventType type, string userId) =>
        TestMessages.Service(id, at, new MessageServiceAction { Type = type, AffectedUserIds = [userId], ActorUserId = userId });

    private static DialogAnalysisResult ThreeAuthorGroup()
    {
        var start = new DateTime(2023, 1, 10, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "c", start),
            TestMessages.Text("m2", "a", start.AddDays(200)),
            TestMessages.Text("m3", "b", start.AddDays(200).AddHours(1)),
        };
        User[] users = [new() { Id = "a", FirstName = "A" }, new() { Id = "b", FirstName = "B" }, new() { Id = "c", FirstName = "C" }];
        return new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);
    }

    [Fact]
    public void GrowthCurve_HoldsTheLastCountToTheHistorysLastDay_WithoutADotThere_OnAnAxisFromZero()
    {
        // Arrange — six people join on day 1, one more on day 3; the chat goes on to day 30.
        var start = new DateTime(2023, 1, 10, 9, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "a", start),
            TestMessages.Service("m2", start.AddDays(1), new MessageServiceAction
            {
                Type = MembershipEventType.Joined, AffectedUserIds = ["b", "c", "d", "e", "f", "g"], ActorUserId = "a",
            }),
            TestMessages.Service("m3", start.AddDays(3), new MessageServiceAction
            {
                Type = MembershipEventType.Joined, AffectedUserIds = ["h"], ActorUserId = "a",
            }),
            TestMessages.Text("m4", "b", start.AddDays(30)),
        };
        User[] users = [.. "abcdefgh".Select(id => new User { Id = id.ToString(), FirstName = id.ToString().ToUpperInvariant() })];
        var tab = BuildTab(new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group));

        // Act
        var curve = tab.GrowthCurve;
        var options = tab.GrowthOptions;

        // Assert
        curve.Select(point => point.Cumulative).Should().Equal(6, 7, 7);
        curve[^1].Date.Should().Be(new DateTime(2023, 2, 9));
        options.Markers.Discrete.Should().ContainSingle().Which.DataPointIndex.Should().Be(2);
        options.Yaxis[0].Min.Should().Be(0);
    }

    private static TestTab BuildTab(DialogAnalysisResult stats, ShownPeriod? shownPeriod = null) =>
        new(stats) { PageShownPeriod = shownPeriod };

    private static DialogAnalysisResult TwoMemberGroup(DateTime lastMessage, params Message[] serviceLines)
    {
        var messages = new List<Message>
        {
            TestMessages.Text("m1", "a", lastMessage.AddDays(-200)),
            TestMessages.Text("m2", "b", lastMessage),
        };
        messages.AddRange(serviceLines);
        User[] users = [new() { Id = "a", FirstName = "A" }, new() { Id = "b", FirstName = "B" }];
        return new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);
    }

    private sealed class TestTab : MemberDynamicsTabComponent
    {
        public TestTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public void UseRoster(DtoChatRoster roster)
        {
            AppState = new ScopedAppState();
            AppState.Residency.PublishStatistics(Statistics.TargetDialogId, Statistics, roster);
        }

        public new bool HasGrowth => base.HasGrowth;
        public new int JoinedCount => base.JoinedCount;
        public new int LeftCount => base.LeftCount;
        public new IReadOnlyList<GrowthPoint> GrowthCurve => base.GrowthCurve;
        public ApexCharts.ApexChartOptions<GrowthPoint> GrowthOptions => GrowthChartOptions;
        public new bool HasNewcomers => base.HasNewcomers;
        public new IReadOnlyList<NewcomerRow> Newcomers => base.Newcomers;
        public new string NewcomerSummary => base.NewcomerSummary;
        public new string NoNewcomersText => base.NoNewcomersText;
        public new string NoFirstMessageText(NewcomerRow newcomer) => base.NoFirstMessageText(newcomer);
        public new IReadOnlyList<RecencySlice> RecencySlices => base.RecencySlices;
        public new IReadOnlyList<RecencyRow> QuietMembers => base.QuietMembers;
        public new string? QuietDaysCountedTo => base.QuietDaysCountedTo;
        public new bool HasQuietMembers => base.HasQuietMembers;
        public new string EveryoneActiveText => base.EveryoneActiveText;
        public new string RecencyTotalLabel => base.RecencyTotalLabel;
    }
}
