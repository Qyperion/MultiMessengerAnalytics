using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class MembersTabComponentTests
{
    [Fact]
    public void Members_ListsEveryPoster_RankedByMessageCountDescending()
    {
        // Arrange & Act
        var stats = Analyses.Group(8);
        var tab = BuildTab(stats);

        var members = tab.GetMembers();

        // Assert
        members.Should().HaveCount(stats.Users.Count);
        members.Select(m => m.Rank).Should().Equal(Enumerable.Range(1, members.Count));
        members.Select(m => m.Messages).Should().BeInDescendingOrder();
    }

    [Fact]
    public void Members_ShareSumsToOne_AndActiveWindowIsWellFormed()
    {
        // Arrange
        var tab = BuildTab(Analyses.Group(8));

        // Act
        var members = tab.GetMembers();

        // Assert
        members.Sum(m => m.Share).Should().BeApproximately(1.0, 1e-9);
        members.Should().OnlyContain(m => m.FirstActive <= m.LastActive);
        members.Should().OnlyContain(m => m.ActiveDays >= 1);
        members.Should().OnlyContain(m => m.Messages > 0);
    }

    [Fact]
    public void Members_RoleRows_AreWellFormed_AndCapAtTwoBadges()
    {
        // Arrange & Act
        var roles = BuildTab(Analyses.Group(14)).GetRoleRows();

        // Assert
        roles.Should().OnlyContain(row => row.Badges.Count >= 1 && row.Badges.Count <= 2);
        roles.Should().OnlyContain(row => row.Badges.Select(badge => badge.Label).Distinct().Count() == row.Badges.Count);
    }

    [Fact]
    public void ActiveMembers_OpenOnLifelines_WithABarPerPoster_FromTheFirstComerDown()
    {
        // Arrange
        var tab = BuildTab(Analyses.Group(8));

        // Act
        var lifelines = tab.GetLifelines();

        // Assert
        tab.View.Should().Be(MembersTabComponent.RosterView.Lifelines);
        lifelines.Lines.Should().HaveCount(tab.GetMembers().Count);
        lifelines.Lines.Select(line => line.FirstDay).Should().BeInAscendingOrder();
        lifelines.Lines.Select(line => line.Messages).Should().BeEquivalentTo(tab.GetMembers().Select(member => member.Messages));
    }

    [Fact]
    public void ActiveMembers_Note_DescribesTheViewOnDisplay()
    {
        // Arrange
        var stats = Analyses.Group(8);
        var tab = BuildTab(stats);
        tab.UseRoster(new DtoChatRoster
        {
            Users = [.. stats.Users.Select(user => new DtoUser { Id = user.Id, FirstName = user.FirstName }), new DtoUser { Id = "silent", FirstName = "Quiet" }],
        });

        // Act
        string lifelinesNote = tab.Note;
        tab.View = MembersTabComponent.RosterView.Table;

        string tableNote = tab.Note;
        tab.View = MembersTabComponent.RosterView.Strips;

        // Assert
        lifelinesNote.Should().Contain("first message").And.Contain("silent members");
        tableNote.Should().Contain("ranked by message count").And.Contain("silent members");
        tab.Note.Should().Contain("a cell per month").And.Contain("silent members");
    }

    [Fact]
    public void ActiveMembers_Note_PromisesNoSilentMembers_WhenEveryoneInTheRosterPosted()
    {
        // Arrange
        var stats = Analyses.Group(8);
        var tab = BuildTab(stats);
        tab.UseRoster(new DtoChatRoster { Users = [.. stats.Users.Select(user => new DtoUser { Id = user.Id, FirstName = user.FirstName })] });

        // Act
        string note = tab.Note;

        // Assert
        note.Should().Contain("first message").And.NotContain("silent members");
    }

    [Fact]
    public void ActiveMembers_Strips_HaveARowPerPoster_FromTheFirstComerDown_WithEveryMessageInACell()
    {
        // Arrange
        var tab = BuildTab(Analyses.Group(8));

        // Act
        var strips = tab.GetStrips();

        // Assert
        var members = tab.GetMembers();
        strips.Rows.Select(row => row.Name).Should().Equal(members.OrderBy(member => member.FirstActive).Select(member => member.Name));
        strips.Rows.Should().OnlyContain(row => row.Cells.Count == strips.Periods.Count);
        strips.Rows.Select(row => row.Cells.Sum(cell => cell.Count)).Should()
            .BeEquivalentTo(members.Select(member => member.Messages));
        tab.GetStrips().Should().BeSameAs(strips, "a new model would redraw the chart on every render");
    }

    [Fact]
    public void SilentMembers_HaveNoCard_OnlyWhenTheRosterIsKnownAndEveryonePosted()
    {
        // Arrange
        var stats = Analyses.Group(5);
        var posters = stats.Users.Select(user => new DtoUser { Id = user.Id, FirstName = user.FirstName }).ToList();
        var everyonePosted = BuildTab(stats);
        var oneSilent = BuildTab(stats);
        var withoutRoster = BuildTab(stats);

        // Act
        everyonePosted.UseRoster(new DtoChatRoster { Users = posters });
        oneSilent.UseRoster(new DtoChatRoster { Users = [.. posters, new DtoUser { Id = "silent", FirstName = "Quiet" }] });

        // Assert
        everyonePosted.NoSilentCard.Should().BeTrue();
        oneSilent.NoSilentCard.Should().BeFalse();
        withoutRoster.NoSilentCard.Should().BeFalse("the card says the roster is unavailable");
    }

    [Fact]
    public void SilentMembersTitle_CountsOnlyAgainstAKnownRoster()
    {
        // Arrange
        var stats = Analyses.Group(5);
        var posters = stats.Users.Select(user => new DtoUser { Id = user.Id, FirstName = user.FirstName }).ToList();
        var oneSilent = BuildTab(stats);
        var withoutRoster = BuildTab(stats);

        // Act
        oneSilent.UseRoster(new DtoChatRoster { Users = [.. posters, new DtoUser { Id = "silent", FirstName = "Quiet" }] });

        // Assert
        oneSilent.SilentTitle.Should().Be("Silent members (1)");
        withoutRoster.SilentTitle.Should().Be("Silent members");
    }

    [Fact]
    public void SilentMembers_AreMembersOnly_NotAnInviterWhoLeftAndNeverWrote()
    {
        // Arrange
        var stats = Analyses.Group(5);
        var tab = BuildTab(stats);
        DtoUser silent = new() { Id = "silent", FirstName = "Quiet" };
        DtoUser inviter = new() { Id = "inviter", FirstName = "Gone" };

        // Act
        tab.UseRoster(new DtoChatRoster
        {
            Users = [.. stats.Users.Select(user => new DtoUser { Id = user.Id, FirstName = user.FirstName }), silent, inviter],
            Participants =
            [
                .. stats.Users.Select(user => new DtoChatParticipant { UserId = user.Id }),
                new DtoChatParticipant { UserId = "silent", InviterUserId = "inviter" },
            ],
        });

        // Assert
        tab.SilentTitle.Should().Be("Silent members (1)");
        tab.SilentNames.Should().Equal("Quiet");
    }

    [Fact]
    public void ThreeOfOneName_KeepTheirNumbers_InAPeriodOnlyOneOfThemWroteIn()
    {
        // Arrange — the member who never wrote comes first in the roster.
        var start = new DateTime(2023, 3, 6, 9, 0, 0);
        Message[] messages =
        [
            TestMessages.Text("1", "a1", start), TestMessages.Text("2", "a2", start.AddHours(1)),
            TestMessages.Text("3", "a2", start.AddYears(1)),
        ];
        User[] users = [new() { Id = "a1", FirstName = "Alex" }, new() { Id = "a2", FirstName = "Alex" }];
        var history = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);
        var period = PeriodSliceService.BuildPeriodSlice(
            history, new PeriodBounds(new DateTime(2024, 1, 1), new DateTime(2025, 1, 1)), StatisticsSettings.Default, TestContext.Current.CancellationToken)!;
        var tab = new TestTab(period) { PageWholeHistory = history };

        // Act
        tab.UseRoster(new DtoChatRoster { Users = [.. new[] { "silent", "a2", "a1" }.Select(id => new DtoUser { Id = id, FirstName = "Alex" })] });

        // Assert
        tab.GetMembers().Select(member => member.Name).Should().Equal("Alex 2");
        tab.SilentNames.Should().Equal("Alex", "Alex 3");
        tab.NameOf("a1").Should().Be("Alex");
        tab.NameOf("silent").Should().Be("Alex 3");
    }

    [Fact]
    public void WithoutAMemberList_NoOneIsCalledSilent_AndTheNoteSaysWhy()
    {
        // Arrange
        var stats = Analyses.Group(5);
        var tab = BuildTab(stats);
        tab.UseRoster(new DtoChatRoster { Users = [.. stats.Users.Select(user => new DtoUser { Id = user.Id, FirstName = user.FirstName })] },
            ProviderSets.AllData & ~(ProviderData.Roster | ProviderData.RosterJoins));

        // Act & Assert
        tab.ShowsSilentMembers.Should().BeFalse();
        tab.Roster.Should().Be(ProviderSets.NoteFor(ProviderData.Roster));
        foreach (var view in Enum.GetValues<MembersTabComponent.RosterView>())
        {
            tab.View = view;
            tab.Note.Should().NotContain("silent members");
        }
    }

    [Fact]
    public void JoinedColumn_ShowsTheStatisticsDay_AsTheFirstActiveColumnBesideItDoes()
    {
        // Arrange — joined at 02:00 on 6 March and wrote five minutes later: 5 March while a day starts at 04:00.
        var joined = new DateTime(2024, 3, 6, 2, 0, 0);
        User[] users = [new() { Id = "a", FirstName = "Ann" }, new() { Id = "b", FirstName = "Bob" }];
        var messages = new[] { TestMessages.Text("1", "a", joined.AddDays(-9)), TestMessages.Text("2", "b", joined.AddMinutes(5)) };
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group,
            [new ChatMember("b", joined, null, ChatMemberRank.Member)]);

        // Act
        var bob = BuildTab(stats).GetMembers().Single(row => row.UserId == "b");

        // Assert
        bob.Joined.Should().Be(new DateTime(2024, 3, 5));
        bob.FirstActive.Should().Be(new DateTime(2024, 3, 5));
    }

    [Fact]
    public async Task MembershipTimeline_StartsWithTheLatestEvents_AndFoldsTheOlderOnes()
    {
        // Arrange — a join a day; Ann adds everyone but herself.
        int joins = StatisticsDisplayConstants.Tables.LongTableShownRows + 5;
        var start = new DateTime(2024, 3, 4, 12, 0, 0);
        User[] users = [new() { Id = "ann", FirstName = "Ann" }];
        Message[] messages =
        [
            TestMessages.Text("text", "ann", start),
            .. Enumerable.Range(1, joins).Select(index => new Message
            {
                MessageId = $"join{index}",
                Date = start.AddDays(index),
                ServiceAction = new MessageServiceAction { Type = MembershipEventType.Joined, AffectedUserIds = [$"u{index}"], ActorUserId = "ann" },
            }),
        ];
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);
        await using var host = new TabRenderHost(new ScopedAppState());

        // Act
        var events = BuildTab(stats).Events;
        string markup = await host.RenderAsync(
            typeof(MembersTab), new Dictionary<string, object> { [nameof(StatisticsTabBase.Statistics)] = stats }, []);

        // Assert
        events.Select(row => row.Date).Should().BeInDescendingOrder().And.HaveCount(joins);
        events[0].MemberIds.Should().Equal($"u{joins}", "ann");
        markup.Should().Contain($" u{joins} joined").And.NotContain(" u1 joined").And.Contain($"Show all {joins} events");
    }

    private static TestTab BuildTab(DialogAnalysisResult stats) => new(stats);

    private sealed class TestTab : MembersTabComponent
    {
        public TestTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public IReadOnlyList<MemberRow> GetMembers() => Members;
        public IReadOnlyList<MemberRoleRow> GetRoleRows() => RoleRows;
        public MemberLifelines GetLifelines() => Lifelines;
        public ActivityStrips GetStrips() => ActivityStrips;
        public IReadOnlyList<MembershipEventRow> Events => MembershipEvents;
        public string Note => ActiveMembersNote;
        public bool NoSilentCard => EveryoneHasPosted;
        public string SilentTitle => SilentMembersTitle;
        public string NameOf(string userId) => ResolveMemberOrRosterName(userId);
        public IEnumerable<string> SilentNames => SilentMembers.Select(member => member.Name);

        public bool ShowsSilentMembers => TellsRoster;
        public string? Roster => LeftOutNote;

        public void UseRoster(DtoChatRoster roster, ProviderData? data = null)
        {
            Statistics = Statistics.ToldOnly(data ?? ProviderSets.AllData);
            AppState = ProviderAppState.Telling(data ?? ProviderSets.AllData);
            AppState.Residency.PublishStatistics(Statistics.TargetDialogId, Statistics, roster);
        }

        public RosterView View
        {
            get => ActiveMembersView;
            set => ActiveMembersView = value;
        }
    }
}
