using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.UnitTests.Application.Services.Wrapped;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class UnknownDataTests
{
    private static readonly ProviderData AllButEdits = ProviderSets.AllData & ~(ProviderData.Edits | ProviderData.ExactEdits);
    private static readonly ProviderData AllButReplies = ProviderSets.AllData & ~ProviderData.ReplyLinks;
    private static readonly ProviderData AllButForwards = ProviderSets.AllData & ~(ProviderData.Forwards | ProviderData.ForwardDates);
    private static readonly ProviderData AllButMemberEvents = ProviderSets.AllData & ~ProviderData.MemberEvents;

    public static TheoryData<string> Conversations => ["private", "group"];

    private static DialogAnalysisResult Conversation(string kind) => kind == "group" ? Analyses.Group(6) : Analyses.Private();

    private static IEnumerable<string> VisibleTabKeys(DialogAnalysisResult statistics)
    {
        static IEnumerable<StatTabDefinition> Flatten(IEnumerable<StatTabDefinition> tabs) =>
            tabs.SelectMany(tab => Flatten(tab.Children).Prepend(tab));

        return Flatten(DialogStatTabs.VisibleFor(statistics, ownerUserId: null, showDebug: false)).Select(tab => tab.Key);
    }

    [Theory]
    [MemberData(nameof(Conversations))]
    public void WithoutEdits_NoScopeCountsThem(string kind)
    {
        // Act
        var statistics = Conversation(kind).ToldOnly(AllButEdits);

        // Assert
        statistics.UsersStatistics.Should().OnlyContain(scope => scope.EditStatistics == null);
    }

    [Theory]
    [MemberData(nameof(Conversations))]
    public void WithEverythingTold_EditsAreCountedAsBefore(string kind)
    {
        // Arrange
        var statistics = Conversation(kind);

        // Act
        var told = statistics.ToldOnly(ProviderSets.AllData);

        // Assert
        told.UsersStatistics.Select(scope => scope.Edits.EditedMessagesCount)
            .Should().Equal(statistics.UsersStatistics.Select(scope => scope.Edits.EditedMessagesCount));
    }

    [Theory]
    [MemberData(nameof(Conversations))]
    public void TheEditsTab_IsOfferedOnlyWhenTheSourceTellsEdits(string kind)
    {
        // Arrange
        var statistics = Conversation(kind);

        // Act & Assert
        VisibleTabKeys(statistics).Should().Contain("editStats");
        VisibleTabKeys(statistics.ToldOnly(AllButEdits)).Should().NotContain("editStats");
    }

    [Fact]
    public void ASummaryOfAnAnalysisWithoutEdits_StoresNone()
    {
        // Arrange
        var statistics = Analyses.Private().ToldOnly(AllButEdits);

        // Act
        var summary = Summaries.Of(statistics, statistics.Users[0].Id);

        // Assert
        summary.All.EditedMessagesCount.Should().Be(0);
    }

    [Fact]
    public void TheEditShare_HasNoValueWithoutEdits()
    {
        // Arrange
        var member = Analyses.Private().ToldOnly(AllButEdits).UsersStatistics[1];

        // Act & Assert
        PairStatRows.EditShare.Magnitude!(member).Should().BeNull();
    }

    [Fact]
    public void TheOverview_SaysOnceThatEditsAreLeftOut()
    {
        // Act & Assert
        new OverviewProbe(Analyses.Private().ToldOnly(AllButEdits)).Note.Should().Be(ProviderSets.NoteFor(ProviderData.Edits));
        new OverviewProbe(Analyses.Private().ToldOnly(ProviderSets.AllData)).Note.Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(Conversations))]
    public void WithoutReplyLinks_NoScopeCountsReplies(string kind)
    {
        // Act
        var statistics = Conversation(kind).ToldOnly(AllButReplies);

        // Assert
        statistics.UsersStatistics.Should().OnlyContain(scope => scope.ReplyStatistics == null);
    }

    [Theory]
    [MemberData(nameof(Conversations))]
    public void WithEverythingTold_RepliesAreCountedAsBefore(string kind)
    {
        // Arrange
        var statistics = Conversation(kind);

        // Act
        var told = statistics.ToldOnly(ProviderSets.AllData);

        // Assert
        told.UsersStatistics.Select(scope => scope.Replies.TotalReplies)
            .Should().Equal(statistics.UsersStatistics.Select(scope => scope.Replies.TotalReplies));
    }

    [Fact]
    public void ResponseTimesBetweenTurns_DoNotNeedReplyLinks()
    {
        // Arrange
        var statistics = Analyses.Private();

        // Act
        var withoutLinks = statistics.ToldOnly(AllButReplies);

        // Assert
        withoutLinks.ResponseLatency.UsersResults.Select(result => result.TurnsCount)
            .Should().Equal(statistics.ResponseLatency.UsersResults.Select(result => result.TurnsCount));
    }

    [Fact]
    public void TheTabsMadeOfReplies_AreOfferedOnlyWithReplyLinks()
    {
        // Arrange
        var statistics = Analyses.Group(6);

        // Act & Assert
        VisibleTabKeys(statistics).Should().Contain(["interactionNetwork", "groupStructure", "replyStats"]);
        VisibleTabKeys(statistics.ToldOnly(AllButReplies)).Should().NotContain(["interactionNetwork", "groupStructure"])
            .And.Contain("replyStats", "the tab keeps the response times between turns");
    }

    [Fact]
    public void WithoutReplyLinks_NoRoleReadsThem()
    {
        // Arrange
        MemberRole[] readReplies = [MemberRole.Responder, MemberRole.Broadcaster, MemberRole.Connector];

        // Act
        var roles = Analyses.Group(6).ToldOnly(AllButReplies).MemberRoles.RolesByUserId.Values.SelectMany(role => role);

        // Assert
        roles.Should().NotContain(readReplies);
    }

    [Fact]
    public void TheOwnerInAGroup_HasNoReplyCountsWithoutReplyLinks()
    {
        // Arrange
        var statistics = Analyses.Group(6);
        var tab = new OverviewProbe(statistics.ToldOnly(AllButReplies));
        var ownerId = statistics.Users[0].Id;

        // Act
        var owner = OwnerInGroup.Of(tab.Shown, tab.Rows, ownerId);

        // Assert
        owner.Should().NotBeNull();
        owner!.RepliesSent.Should().BeNull();
        owner.RepliesReceived.Should().BeNull();
    }

    [Fact]
    public void AGroupsOverview_NamesReplyLinks_APrivateChatsLeavesThemToItsTab()
    {
        // Act & Assert
        new OverviewProbe(Analyses.Group(6).ToldOnly(AllButReplies)).Note.Should().Be(ProviderSets.NoteFor(ProviderData.ReplyLinks));
        new OverviewProbe(Analyses.Private().ToldOnly(AllButReplies)).Note.Should().BeNull();
    }

    [Fact]
    public void TheRepliesTab_SaysWhatItLeftOut()
    {
        // Act
        var probe = new RepliesProbe(Analyses.Private().ToldOnly(AllButReplies));

        // Assert
        probe.Replies.Should().BeNull();
        probe.Note.Should().Be(ProviderSets.NoteFor(ProviderData.ReplyLinks));
    }

    [Theory]
    [MemberData(nameof(Conversations))]
    public void WithoutForwards_TheyAreNotCounted(string kind)
    {
        // Act
        var statistics = Conversation(kind).ToldOnly(AllButForwards);

        // Assert
        statistics.Forwards.Should().BeNull();
        VisibleTabKeys(statistics).Should().NotContain("forwardStats");
    }

    [Fact]
    public void APrivateChatWithoutAForward_KeepsItsTab_WhenTheSourceTellsForwards() =>
        VisibleTabKeys(Analyses.Private().ToldOnly(ProviderSets.AllData)).Should().Contain("forwardStats");

    [Fact]
    public void TheOverview_DropsTheForwardedRows_AndNamesEverythingItsTabsLack()
    {
        // Act
        var told = new OverviewProbe(Analyses.Private().ToldOnly(ProviderSets.AllData));
        var untold = new OverviewProbe(Analyses.Private().ToldOnly(AllButForwards & AllButEdits));

        // Assert
        told.CountRows.Should().Contain(["Forwarded", "Forwarded %"]);
        untold.CountRows.Should().NotContain(["Forwarded", "Forwarded %"]);
        untold.Note.Should().Be(ProviderSets.NoteFor(ProviderData.Edits | ProviderData.Forwards));
    }

    [Fact]
    public void WithoutMemberEvents_NoJoinOrLeaveIsCounted()
    {
        // Arrange
        var statistics = Analyses.Group(6, membershipEvents: true);

        // Act
        var untold = statistics.ToldOnly(AllButMemberEvents);

        // Assert
        statistics.MemberDynamics.NetChangePoints.Should().NotBeEmpty();
        untold.Membership.Should().BeNull();
        untold.MemberDynamics.NetChangePoints.Should().BeEmpty();
        untold.MemberDynamics.Newcomers.Should().BeEmpty();
        untold.MemberDynamics.ActivityRecency.Should().HaveSameCount(statistics.MemberDynamics.ActivityRecency);
    }

    [Fact]
    public void TheDynamicsTab_KeepsNewcomersOnlyWhileAJoinCanBeKnown()
    {
        // Arrange
        var statistics = Analyses.Group(6, membershipEvents: true);

        // Act
        var neither = new DynamicsProbe(statistics.ToldOnly(
            ProviderSets.AllData & ~(ProviderData.MemberEvents | ProviderData.Roster | ProviderData.RosterJoins)));
        var rosterOnly = new DynamicsProbe(statistics.ToldOnly(AllButMemberEvents));
        var listWithoutJoins = new DynamicsProbe(statistics.ToldOnly(AllButMemberEvents & ~ProviderData.RosterJoins));
        var eventsOnly = new DynamicsProbe(statistics.ToldOnly(ProviderSets.AllData & ~(ProviderData.Roster | ProviderData.RosterJoins)));

        // Assert
        neither.KeepsNewcomers.Should().BeFalse();
        neither.Note.Should().Be(ProviderSets.NoteFor(ProviderData.Roster | ProviderData.MemberEvents));
        rosterOnly.KeepsNewcomers.Should().BeTrue();
        rosterOnly.Changes.Should().BeFalse();
        listWithoutJoins.KeepsNewcomers.Should().BeFalse("a member list without join dates names no newcomer");
        eventsOnly.KeepsNewcomers.Should().BeTrue();
        eventsOnly.Changes.Should().BeTrue();
        eventsOnly.Note.Should().Be(ProviderSets.NoteFor(ProviderData.Roster));
    }

    [Fact]
    public void Global_DropsTheRowsItsSourceDoesNotTell()
    {
        // Arrange
        ChatSummary[] chats = [Summaries.Chat("chat", 100)];
        var untold = SourceData.All & ~(SourceData.Edits | SourceData.Forwards);

        // Act
        var told = new GlobalMeVsPartnersView(new GlobalAnalysisResult(chats), DialogKind.Private, new StatisticsConfiguration());
        var left = new GlobalMeVsPartnersView(new GlobalAnalysisResult(chats, knownData: untold), DialogKind.Private, new StatisticsConfiguration());

        // Assert
        told.Rows.Select(row => row.Key).Should().Contain(["forwarded", "edited"]);
        left.Rows.Select(row => row.Key).Should().NotContain(["forwarded", "edited"])
            .And.HaveCount(told.Rows.Count - 2);
    }

    [Fact]
    public void GlobalTabs_SayOnceWhatTheyLeftOut()
    {
        // Arrange
        var result = new GlobalAnalysisResult([], knownData: SourceData.All & ~(SourceData.Edits | SourceData.Forwards));

        // Act & Assert
        new GlobalOverviewProbe(result).Note.Should().Be(ProviderSets.NoteFor(ProviderData.Edits | ProviderData.Forwards));
        new GlobalCountsProbe(result).Note.Should().Be(ProviderSets.NoteFor(ProviderData.Forwards));
        new GlobalOverviewProbe(new GlobalAnalysisResult([])).Note.Should().BeNull();
        new GlobalCountsProbe(new GlobalAnalysisResult([])).Note.Should().BeNull();
    }

    [Fact]
    public void AGlobalScopeWhereSomeChatsTellLess_SaysApartWhatNoChatOfTheProviderTells()
    {
        // Arrange
        var appState = ProviderAppState.Telling(ProviderData.Edits | ProviderData.Forwards);
        var told = SourceData.All & ~(SourceData.Edits | SourceData.Forwards | SourceData.Calls | SourceData.CallDurations
            | SourceData.MediaDetails | SourceData.Reactions);
        var result = new GlobalAnalysisResult([], knownData: told);

        // Act
        var note = new GlobalOverviewProbe(result, appState).Note;

        // Assert
        note.Should().Be($"{ProviderSets.SourceName} has no calls, no file sizes or lengths of voice messages and no reactions. "
            + "At least one chat export in this scope does not tell which messages were edited or forwarded, so what is built on them is left out.");
    }

    [Fact]
    public void GlobalChatsTable_DoesNotOfferRecordingLengths_ToASourceWithoutThem()
    {
        // Arrange
        string[] selected = [ChatTableColumns.Messages, ChatTableColumns.VoiceAndVideo];

        // Act
        var offered = ChatTableColumns.OfferedIn(isGroup: false, SourceData.All & ~SourceData.MediaDetails).Select(column => column.Key);
        var visible = ChatTableColumns.VisibleKeys(isGroup: false, selected, SourceData.All & ~SourceData.MediaDetails);

        // Assert
        offered.Should().NotContain(ChatTableColumns.VoiceAndVideo);
        visible.Should().Equal(ChatTableColumns.Messages);
        ChatTableColumns.VisibleKeys(isGroup: false, selected).Should().Contain(ChatTableColumns.VoiceAndVideo);
    }

    [Fact]
    public void Wrapped_WithoutReplyLinks_HasNoReplyFacts()
    {
        // Arrange
        var when = new DateTime(2024, 6, 1, 10, 0, 0);
        var history = WrappedBuilderFixtures.Private(
            TestMessages.Text("a1", WrappedBuilderFixtures.UserA.Id, when, "hello there"),
            TestMessages.Text("b1", WrappedBuilderFixtures.UserB.Id, when.AddMinutes(1), "hi")).ToldOnly(AllButReplies);

        // Act
        var year = WrappedBuilderFixtures.Build(history, 2024);

        // Assert
        year.RepliesCount.Should().Be(0);
    }

    private sealed class GlobalOverviewProbe : GlobalOverviewTabComponent
    {
        public GlobalOverviewProbe(GlobalAnalysisResult result, ScopedAppState? appState = null)
        {
            AppState = appState ?? ProviderAppState.Telling(ProviderData.None);
            Result = result;
        }

        public string? Note => LeftOutNote;
    }

    private sealed class GlobalCountsProbe : GlobalAggregatesCountsTabComponent
    {
        public GlobalCountsProbe(GlobalAnalysisResult result)
        {
            AppState = ProviderAppState.Telling(ProviderData.None);
            Result = result;
        }

        public string? Note => ForwardsNote;
    }

    private sealed class DynamicsProbe : MemberDynamicsTabComponent
    {
        public DynamicsProbe(DialogAnalysisResult statistics)
        {
            Statistics = statistics;
            AppState = ProviderAppState.Telling(ProviderData.None);
        }

        public bool KeepsNewcomers => ShowsNewcomers;

        public bool Changes => TellsMemberEvents;

        public string? Note => LeftOutNote;
    }

    private sealed class RepliesProbe : ReplyStatisticsTabComponent
    {
        public RepliesProbe(DialogAnalysisResult statistics)
        {
            Statistics = statistics;
            AppState = ProviderAppState.Telling(ProviderData.None);
        }

        public object? Replies => ReplyStats;

        public string? Note => ReplyLinksNote;
    }

    private sealed class OverviewProbe : CountStatisticsTabComponent
    {
        public OverviewProbe(DialogAnalysisResult statistics)
        {
            Statistics = statistics;
            AppState = ProviderAppState.Telling(ProviderData.None);
        }

        public string? Note => LeftOutNote;

        public DialogAnalysisResult Shown => Statistics;

        public IEnumerable<string> CountRows => StatsSections.SelectMany(section => section.Rows).Select(stat => stat.StatName);

        public IReadOnlyList<LeaderboardRow> Rows => Leaderboard;
    }
}
