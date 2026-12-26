using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs.DialogStatsFixture;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs;

public class DialogStatTabVisibilityTests
{
    [Fact]
    public void VisibleStatTabs_IncludesMembers_OnlyForGroups()
    {
        // Arrange & Act
        var group = BuildComponent("g", BuildGroup());
        var priv = BuildComponent("p", BuildPrivate());

        // Assert
        group.GetVisibleTabKeys().Should().Contain("members");
        priv.GetVisibleTabKeys().Should().NotContain("members");
    }

    [Fact]
    public void VisibleStatTabs_IncludesInteractionsAndInfluence_OnlyForGroups()
    {
        // Arrange & Act
        var group = BuildComponent("g", BuildGroup());
        var priv = BuildComponent("p", BuildPrivate());

        // Assert
        group.GetVisibleTabKeys().Should().Contain(["interactions", "influence"]);
        priv.GetVisibleTabKeys().Should().NotContain("interactions");
        priv.GetVisibleTabKeys().Should().NotContain("influence");
    }

    [Fact]
    public void Members_IsParentTab_OpeningOnRoster_WithProfileAndDynamics()
    {
        // Arrange & Act
        var group = BuildComponent("g", BuildGroup());

        // Assert
        group.GetChildKeys("members").Should().Equal("membersRoster", "memberProfile", "memberDynamics");
    }

    [Fact]
    public void Interactions_IsParentTab_OpeningOnNetwork_WithCommunitiesMentionsInvitesPairsReactions()
    {
        // Arrange & Act
        var group = BuildComponent("g", BuildGroup(withMentions: true));

        // Assert
        group.GetChildKeys("interactions").Should().Equal(
            "interactionNetwork", "groupStructure", "groupMentions", "groupInvites", "pairAnalysis", "reactionInsights");
    }

    [Fact]
    public void Mentions_IsHidden_ForAGroupWithoutResolvedMentions_AndItsAddressOpensNetwork()
    {
        // Arrange & Act
        var group = BuildComponent("g", BuildGroup());

        // Assert
        group.GetChildKeys("interactions").Should().NotContain("groupMentions");
        group.ResolveSubTabKey("interactions", "groupMentions").Should().Be("interactionNetwork");
        BuildComponent("m", BuildGroup(withMentions: true)).ResolveSubTabKey("interactions", "groupMentions").Should().Be("groupMentions");
    }

    [Fact]
    public void Influence_IsParentTab_OpeningOnRanking_WithTrends()
    {
        // Arrange & Act
        var group = BuildComponent("g", BuildGroup());

        // Assert
        group.GetChildKeys("influence").Should().Equal("influenceRanking", "influenceTrends");
    }

    [Fact]
    public void Time_OffersDateStatisticsAndDayStarters_ForBothKinds()
    {
        // Act & Assert
        BuildComponent("g", BuildGroup()).GetChildKeys("time").Should().Equal("dateStats", "dailyOpenerStats");
        BuildComponent("p", BuildPrivate()).GetChildKeys("time").Should().Equal("dateStats", "dailyOpenerStats");
    }

    [Fact]
    public void Trends_IsTitledTrends_WithYearOverYearLast_ForBothKinds()
    {
        // Act & Assert
        foreach (var component in new[] { BuildComponent("g", BuildGroup()), BuildComponent("p", BuildPrivate()) })
        {
            component.GetTabTitle("overTime").Should().Be("Trends");
            component.GetChildKeys("overTime").Should().Equal("volumeTrends", "styleTrends", "rhythmTrends", "relationshipTrends", "erasTrends", "yearOverYear");
        }
    }

    [Fact]
    public void Conversations_SplitsSessionsIntoSubTabs_WithCompanionsOnlyForGroups()
    {
        // Act & Assert
        BuildComponent("g", BuildGroup()).GetChildKeys("conversations").Should().Equal(
            "sessionStats", "sessionCompanions", "initiativeStats", "killerReviverStats", "monologueStats", "followUps", "synchrony", "balance");
        BuildComponent("p", BuildPrivate()).GetChildKeys("conversations").Should().Equal(
            "sessionStats", "initiativeStats", "killerReviverStats", "monologueStats", "followUps", "synchrony", "balance");
    }

    [Fact]
    public void CompanionsAddress_OpensSessions_OnAPrivatePage()
    {
        // Act & Assert
        BuildComponent("p", BuildPrivate()).ResolveSubTabKey("conversations", "sessionCompanions").Should().Be("sessionStats");
        BuildComponent("g", BuildGroup()).ResolveSubTabKey("conversations", "sessionCompanions").Should().Be("sessionCompanions");
    }

    [Fact]
    public void TabLinks_ReachKillersAndRevivers_OnBothKinds_AndCompanionsOnlyOnAGroupPage()
    {
        // Arrange & Act
        var group = BuildComponent("g", BuildGroup()).GetTabLinks();
        var priv = BuildComponent("p", BuildPrivate()).GetTabLinks();

        // Assert
        group.To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.KillerReviverTabKey)
            .Should().Be(new StatTabLink("Conversations", "Killers & revivers", "/dialogs/g/statistics?tab=conversations&sub=killerReviverStats"));
        priv.To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.KillerReviverTabKey)
            .Should().Be(new StatTabLink("Conversations", "Killers & revivers", "/dialogs/p/statistics?tab=conversations&sub=killerReviverStats"));
        group.To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.SessionCompanionsTabKey).Should().NotBeNull();
        priv.To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.SessionCompanionsTabKey).Should().BeNull();
    }

    [Fact]
    public void VisibleStatTabs_HidesDebugTab_ByDefault_ForBothKinds()
    {
        // Act & Assert
        BuildComponent("g", BuildGroup()).GetVisibleTabKeys().Should().NotContain("debug");
        BuildComponent("p", BuildPrivate()).GetVisibleTabKeys().Should().NotContain("debug");
    }

    [Fact]
    public void VisibleStatTabs_HidesCallsAndConversations_ForBotDialogs()
    {
        // Arrange & Act
        var bot = BuildComponent("b", BuildPrivate(counterpartIsBot: true));

        // Assert
        bot.GetVisibleTabKeys().Should().NotContain(["callStats", "conversations"]);
    }

    [Fact]
    public void DayStartersAndRelationship_AreHidden_ForABot_AndShown_ForAPerson()
    {
        // Arrange & Act
        var bot = BuildComponent("b", BuildPrivate(counterpartIsBot: true));
        var person = BuildComponent("p", BuildPrivate());

        // Assert
        bot.GetChildKeys("time").Should().Equal("dateStats");
        bot.GetChildKeys("overTime").Should().NotContain("relationshipTrends");
        bot.ResolveSubTabKey("time", "dailyOpenerStats").Should().Be("dateStats");
        person.GetChildKeys("time").Should().Contain("dailyOpenerStats");
        person.GetChildKeys("overTime").Should().Contain("relationshipTrends");
    }

    [Fact]
    public void VisibleStatTabs_KeepsCallsAndConversations_ForPrivateDialogs_EvenWithoutCalls()
    {
        // Arrange & Act
        var priv = BuildComponent("p", BuildPrivate());
        var silent = BuildComponent("s", BuildPrivate(withCalls: false));

        // Assert
        priv.GetVisibleTabKeys().Should().Contain(["callStats", "conversations"]);
        silent.GetVisibleTabKeys().Should().Contain(["callStats", "conversations"]);
    }

    [Fact]
    public void VisibleStatTabs_ShowsCalls_ForGroups_OnlyWhenTheyHaveCalls()
    {
        // Arrange & Act
        var withCalls = BuildComponent("g", BuildGroup());
        var withoutCalls = BuildComponent("q", BuildGroup(withCalls: false));
        var withGroupCall = BuildComponent("v", BuildGroup(withCalls: false, withGroupCall: true));

        // Assert
        withCalls.GetVisibleTabKeys().Should().Contain("callStats");
        withoutCalls.GetVisibleTabKeys().Should().NotContain("callStats");
        withGroupCall.GetVisibleTabKeys().Should().Contain("callStats");
        withoutCalls.GetVisibleTabKeys().Should().Contain("conversations");
    }

    [Fact]
    public void AGroupWithInvitesToACallAlone_HasTheCallsTab_ButNoCallToSearchFor()
    {
        // Arrange
        var users = TestUsers.AliceBobCara();
        Message[] messages =
        [
            TestMessages.Text("1", "u1", NotesStart),
            new() { MessageId = "2", Date = NotesStart.AddHours(1), ServiceEvent = new MessageServiceEvent { Kind = ServiceEventKind.GroupCallInvite, ActorUserId = "u2" } },
        ];
        var invited = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var page = BuildComponent("g", invited);

        // Assert
        page.GetVisibleTabKeys().Should().Contain("callStats");
        CallSearchProbe.Shows(invited).Should().BeFalse();
    }

    [Fact]
    public void VoiceVideo_IsHidden_ForAGroupOrABotWithoutVoiceOrVideo_AndItsAddressOpensMediaStatistics()
    {
        // Arrange & Act
        var group = BuildComponent("g", BuildGroup(withVoice: false));
        var bot = BuildComponent("b", BuildPrivate(counterpartIsBot: true, withVoice: false));

        // Assert
        group.GetChildKeys("media").Should().NotContain("voiceStats");
        bot.GetChildKeys("media").Should().NotContain("voiceStats");
        group.ResolveSubTabKey("media", "voiceStats").Should().Be("mediaStats");
    }

    [Fact]
    public void VoiceVideo_IsShown_WhenThereIsVoiceOrVideo_AndForAPrivateDialogEitherWay()
    {
        // Act & Assert
        BuildComponent("g", BuildGroup()).GetChildKeys("media").Should().Contain("voiceStats");
        BuildComponent("b", BuildPrivate(counterpartIsBot: true)).GetChildKeys("media").Should().Contain("voiceStats");
        BuildComponent("p", BuildPrivate(withVoice: false)).GetChildKeys("media").Should().Contain("voiceStats");
    }

    [Fact]
    public void Reactions_IsHidden_ForAGroupOrABotWithoutReactions_AndItsAddressOpensReplies()
    {
        // Arrange & Act
        var group = BuildComponent("g", BuildGroup(withReactions: false));
        var bot = BuildComponent("b", BuildPrivate(counterpartIsBot: true, withReactions: false));

        // Assert
        group.GetChildKeys("engagement").Should().Equal("replyStats", "editStats");
        bot.GetChildKeys("engagement").Should().Equal("replyStats", "editStats");
        group.ResolveSubTabKey("engagement", "reactionStats").Should().Be("replyStats");
    }

    [Fact]
    public void Reactions_IsShown_WhenThereIsAReaction_AndForAPrivateDialogEitherWay()
    {
        // Act & Assert
        BuildComponent("g", BuildGroup()).GetChildKeys("engagement").Should().Contain("reactionStats");
        BuildComponent("b", BuildPrivate(counterpartIsBot: true)).GetChildKeys("engagement").Should().Contain("reactionStats");
        BuildComponent("p", BuildPrivate(withReactions: false)).GetChildKeys("engagement").Should().Contain("reactionStats");
    }

    [Fact]
    public void Forwards_IsHidden_ForAGroupOrABotWithoutForwards()
    {
        // Act & Assert
        BuildComponent("g", BuildGroup(withForwards: false)).GetChildKeys("media").Should().NotContain("forwardStats");
        BuildComponent("b", BuildPrivate(counterpartIsBot: true, withForwards: false)).GetChildKeys("media").Should().NotContain("forwardStats");
    }

    [Fact]
    public void Forwards_IsShown_WhenThereIsAForward_AndForAPrivateDialogEitherWay()
    {
        // Act & Assert
        BuildComponent("g", BuildGroup()).GetChildKeys("media").Should().Contain("forwardStats");
        BuildComponent("b", BuildPrivate(counterpartIsBot: true)).GetChildKeys("media").Should().Contain("forwardStats");
        BuildComponent("p", BuildPrivate(withForwards: false)).GetChildKeys("media").Should().Contain("forwardStats");
    }

    [Fact]
    public void Invites_IsHidden_ForAGroupWhoseParticipantListNamesNoInviter_AndItsAddressOpensNetwork()
    {
        // Arrange & Act
        var group = BuildComponent("g", BuildGroup(withInvites: false));

        // Assert
        group.GetChildKeys("interactions").Should().NotContain("groupInvites");
        group.ResolveSubTabKey("interactions", "groupInvites").Should().Be("interactionNetwork");
        BuildComponent("i", BuildGroup()).GetChildKeys("interactions").Should().Contain("groupInvites");
    }

    [Fact]
    public void ReactionInsights_IsHidden_BelowTenAttributedReactions_HoweverManyReactionsTheGroupHas_AndItsAddressOpensNetwork()
    {
        // Arrange & Act
        var few = BuildComponent("g", BuildGroup(attributedReactions: MinAttributedReactions - 1));
        var none = BuildComponent("n", BuildGroup(withReactions: false));

        // Assert
        few.GetChildKeys("engagement").Should().Contain("reactionStats", "the group's reactions are still counted");
        few.GetChildKeys("interactions").Should().NotContain("reactionInsights");
        none.GetChildKeys("interactions").Should().NotContain("reactionInsights");
        few.ResolveSubTabKey("interactions", "reactionInsights").Should().Be("interactionNetwork");
    }

    [Fact]
    public void ReactionInsights_IsShown_FromTenAttributedReactions()
    {
        // Act & Assert
        BuildComponent("g", BuildGroup(attributedReactions: MinAttributedReactions))
            .GetChildKeys("interactions").Should().Contain("reactionInsights");
    }

    [Fact]
    public void TabLinks_AddressATabOfThisPage()
    {
        // Arrange & Act
        var links = BuildComponent("p", BuildPrivate()).GetTabLinks();

        // Assert
        links.To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.BalanceTabKey)
            .Should().Be(new StatTabLink("Conversations", "Balance", "/dialogs/p/statistics?tab=conversations&sub=balance"));
        links.To(DialogStatTabKeys.TimeTabKey, "noSuchTab").Should().BeNull();
    }

    [Fact]
    public void TabLinks_HaveNoAddress_ForATabTheConversationDoesNotShow()
    {
        // Arrange & Act
        var links = BuildComponent("b", BuildPrivate(counterpartIsBot: true)).GetTabLinks();

        // Assert
        links.To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.BalanceTabKey).Should().BeNull();
        links.To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.SessionsTabKey).Should().BeNull();
        links.To(DialogStatTabKeys.TimeTabKey, DialogStatTabKeys.DayStartersTabKey).Should().BeNull();
        links.To(DialogStatTabKeys.TimeTabKey, DialogStatTabKeys.DateStatisticsTabKey).Should().NotBeNull();
    }

    [Fact]
    public void TabLinks_ReachSynchrony_ExceptOnABotPage()
    {
        // Arrange & Act
        var priv = BuildComponent("p", BuildPrivate()).GetTabLinks()
            .To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.SynchronyTabKey);
        var group = BuildComponent("g", BuildGroup()).GetTabLinks()
            .To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.SynchronyTabKey);
        var bot = BuildComponent("b", BuildPrivate(counterpartIsBot: true)).GetTabLinks()
            .To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.SynchronyTabKey);

        // Assert
        priv.Should().Be(new StatTabLink("Conversations", "Synchrony", "/dialogs/p/statistics?tab=conversations&sub=synchrony"));
        priv?.Path.Should().Be("Conversations → Synchrony");
        group.Should().NotBeNull();
        bot.Should().BeNull();
    }

    [Fact]
    public void TabLinks_ReachTheInfluenceRanking_OnlyOnAGroupPage()
    {
        // Arrange & Act
        var group = BuildComponent("g", BuildGroup()).GetTabLinks();
        var priv = BuildComponent("p", BuildPrivate()).GetTabLinks();

        // Assert
        group.To(DialogStatTabKeys.InfluenceTabKey, DialogStatTabKeys.InfluenceRankingTabKey)
            .Should().Be(new StatTabLink("Influence", "Ranking", "/dialogs/g/statistics?tab=influence&sub=influenceRanking"));
        priv.To(DialogStatTabKeys.InfluenceTabKey, DialogStatTabKeys.InfluenceRankingTabKey).Should().BeNull();
    }

    [Fact]
    public void VisibleStatTabs_LeaveTheTwoPersonViewsOut_ForSavedMessages()
    {
        // Arrange & Act
        var saved = BuildComponent(TestPeople.OwnerId, BuildPrivate(dialogId: TestPeople.OwnerId), TestPeople.OwnerId);

        // Assert
        saved.GetVisibleTabKeys().Should().NotContain("callStats");
        saved.GetChildKeys("text").Should().Equal("wordsStats", "writingAnalysis", "questions");
        saved.GetChildKeys("time").Should().Equal("dateStats");
        saved.GetChildKeys("overTime").Should().Equal("volumeTrends", "styleTrends", "rhythmTrends", "erasTrends", "yearOverYear");
        saved.GetChildKeys("conversations").Should().Equal("sessionStats");
        saved.GetTabLinks().To(DialogStatTabKeys.ConversationsTabKey, DialogStatTabKeys.BalanceTabKey).Should().BeNull();
    }

    [Fact]
    public void EmptySubTabs_AreLeftOut_ForSavedMessages_AsForABot()
    {
        // Arrange
        var notes = SavedMessagesOf(
            TestMessages.Text("1", TestPeople.OwnerId, NotesStart, "Buy bread"),
            TestMessages.Text("2", TestPeople.OwnerId, NotesStart.AddHours(1), "Call the plumber"));

        // Act
        var saved = BuildComponent(TestPeople.OwnerId, notes, TestPeople.OwnerId);

        // Assert
        saved.GetChildKeys("text").Should().Equal("wordsStats", "writingAnalysis");
        saved.GetChildKeys("media").Should().Equal("mediaStats");
        saved.GetChildKeys("engagement").Should().Equal("editStats");
    }

    [Fact]
    public void QuestionsAndReplies_OfSavedMessages_AreShown_OnceItHoldsThem()
    {
        // Arrange
        var notes = SavedMessagesOf(
            TestMessages.Text("1", TestPeople.OwnerId, NotesStart, "Where are the keys?"),
            TestMessages.Text("2", TestPeople.OwnerId, NotesStart.AddHours(1), "In the drawer", replyTo: "1"));

        // Act
        var saved = BuildComponent(TestPeople.OwnerId, notes, TestPeople.OwnerId);

        // Assert
        saved.GetChildKeys("text").Should().Contain("questions");
        saved.GetChildKeys("engagement").Should().Contain("replyStats");
    }

    [Fact]
    public void Questions_IsHidden_ForAGroupWithoutAQuestion_ButKeptForAPrivateChat()
    {
        // Arrange
        Message[] statements =
        [
            TestMessages.Text("1", TestPeople.OwnerId, NotesStart, "Morning"),
            TestMessages.Text("2", TestPeople.PartnerId, NotesStart.AddMinutes(5), "Morning to you"),
        ];
        User[] people = [new() { Id = TestPeople.OwnerId, FirstName = "Me" }, new() { Id = TestPeople.PartnerId, FirstName = "Ann" }];

        // Act
        var group = BuildComponent("g", new DialogAnalysisResult("g", "Group", statements, people, new StatisticsConfiguration(), DialogKind.Group));
        var priv = BuildComponent("p", Analyses.PrivateChat("p", "Ann", statements, people));

        // Assert
        group.GetChildKeys("text").Should().NotContain("questions");
        priv.GetChildKeys("text").Should().Contain("questions");
    }

    [Fact]
    public void VisibleStatTabs_KeepTheTwoPersonViews_ForAPrivateChatOfTheSameOwner()
    {
        // Arrange & Act
        var priv = BuildComponent("p", BuildPrivate(), TestPeople.OwnerId);

        // Assert
        priv.GetVisibleTabKeys().Should().Contain("callStats");
        priv.GetChildKeys("text").Should().Contain(["wordComparison", "styleFingerprint"]);
        priv.GetChildKeys("time").Should().Contain("dailyOpenerStats");
        priv.GetChildKeys("overTime").Should().Contain("relationshipTrends");
        priv.GetChildKeys("conversations").Should().Equal(
            "sessionStats", "initiativeStats", "killerReviverStats", "monologueStats", "followUps", "synchrony", "balance");
    }

    [Fact]
    public void MessagesCallSearch_IsLeftOut_ForSavedMessages()
    {
        // Act & Assert
        CallSearchProbe.Shows(BuildPrivate(dialogId: TestPeople.OwnerId), TestPeople.OwnerId).Should().BeFalse();
        CallSearchProbe.Shows(BuildPrivate(), TestPeople.OwnerId).Should().BeTrue();
    }

    [Fact]
    public void MessagesCallSearch_IsOffered_WhereTheChatCanHoldACallToFind()
    {
        // Act & Assert
        CallSearchProbe.Shows(BuildPrivate(withCalls: false)).Should().BeTrue();
        CallSearchProbe.Shows(BuildPrivate(counterpartIsBot: true)).Should().BeFalse();
        CallSearchProbe.Shows(BuildGroup(withCalls: false)).Should().BeFalse();
        CallSearchProbe.Shows(BuildGroup(withCalls: false, withGroupCall: true)).Should().BeTrue();
    }

    [Fact]
    public void NoGroupOnlyTab_IsReachable_ForPrivateDialogs()
    {
        // Arrange
        var priv = BuildComponent("p", BuildPrivate());

        // Act
        var leaking = FlattenComponentTypes(priv.VisibleTabs)
            .Where(type => typeof(IGroupOnlyTab).IsAssignableFrom(type))
            .Select(type => type.Name)
            .ToList();

        // Assert
        leaking.Should().BeEmpty(
            "a tab marked IGroupOnlyTab must live only under a key IsTabVisible gates on DialogKind.Group; " +
            "reaching one in the private view means it was registered under an ungated key");
    }

    [Fact]
    public void EveryGroupOnlyTab_IsReachable_ForGroups()
    {
        // Arrange & Act
        var group = BuildComponent("g", BuildGroup(withMentions: true));

        var declared = FlattenComponentTypes(DialogStatTabs.All)
            .Where(type => typeof(IGroupOnlyTab).IsAssignableFrom(type))
            .ToHashSet();
        var reachable = FlattenComponentTypes(group.VisibleTabs)
            .Where(type => typeof(IGroupOnlyTab).IsAssignableFrom(type))
            .ToHashSet();

        // Assert
        declared.Should().NotBeEmpty("the group-native tabs carry the marker");
        reachable.Should().BeEquivalentTo(declared, "every group-only tab must render for a group dialog");
    }

    [Fact]
    public void GroupNativeTabs_CarryTheGroupOnlyMarker()
    {
        // Without this list, unmarking a tab would pass both reflection tests above while it loses its N=2 gate.

        // Arrange & Act
        Type[] groupNative =
        [
            typeof(MembersTabComponent), typeof(MemberProfileTabComponent), typeof(MemberDynamicsTabComponent),
            typeof(InteractionNetworkTabComponent), typeof(GroupCommunitiesTabComponent), typeof(GroupMentionsTabComponent),
            typeof(GroupInvitesTabComponent), typeof(PairAnalysisTabComponent),
            typeof(ReactionInsightsTabComponent), typeof(InfluenceTabComponent), typeof(InfluenceTrendsTabComponent),
            typeof(SessionCompanionsTabComponent),
        ];

        // Assert
        groupNative.Should().AllSatisfy(type =>
            typeof(IGroupOnlyTab).IsAssignableFrom(type).Should().BeTrue($"{type.Name} is group-native"));
    }

    private static readonly DateTime NotesStart = new(2024, 3, 4, 9, 0, 0, DateTimeKind.Utc);

    private static DialogAnalysisResult SavedMessagesOf(params Message[] notes) =>
        Analyses.PrivateChat(TestPeople.OwnerId, "Saved Messages", notes, [new User { Id = TestPeople.OwnerId, FirstName = "Me" }]);

    private static IEnumerable<Type> FlattenComponentTypes(IEnumerable<StatTabDefinition> tabs)
    {
        foreach (var tab in tabs)
        {
            if (tab.ComponentType is not null)
                yield return tab.ComponentType;
            foreach (var childType in FlattenComponentTypes(tab.Children))
                yield return childType;
        }
    }

    private sealed class CallSearchProbe : MessagesSearchingTabComponent
    {
        public CallSearchProbe() => AppState = new ScopedAppState();

        public static bool Shows(DialogAnalysisResult statistics) => new CallSearchProbe { Statistics = statistics }.ShowsCallSearch;

        public static bool Shows(DialogAnalysisResult statistics, string ownerUserId)
        {
            var probe = new CallSearchProbe
            {
                Statistics = statistics,
                AppState = new ScopedAppState { User = new DtoUser { Id = ownerUserId } }
            };
            return probe.ShowsCallSearch;
        }
    }
}
