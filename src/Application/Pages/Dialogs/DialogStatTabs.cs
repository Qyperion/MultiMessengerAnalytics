using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;

using static MultiMessengerAnalytics.Application.Navigation.DialogStatTabKeys;

using Fas = Rocket.Surgery.Blazor.FontAwesome6.Free.FaSolid;

namespace MultiMessengerAnalytics.Application.Pages.Dialogs;

/// <summary>Keys and order are part of the page address.</summary>
public static class DialogStatTabs
{
    public static IReadOnlyList<StatTabDefinition> All { get; } =
    [
        new(OverviewTabKey, "Overview", Fas.Calculator, typeof(CountStatisticsTab), []),
        new(MembersTabKey, "Members", Fas.Users, null,
        [
            new(MembersRosterTabKey, "Roster", Fas.Users, typeof(MembersTab), []),
            new(MemberProfileTabKey, "Profile", Fas.IdCard, typeof(MemberProfileTab), []),
            new(MemberDynamicsTabKey, "Dynamics", Fas.ArrowTrendUp, typeof(MemberDynamicsTab), []),
        ]),
        new(HighlightsTabKey, "Highlights", Fas.Trophy, typeof(HighlightsTab), []),
        new(TextTabKey, "Text", Fas.FileWord, null,
        [
            new(WordsTabKey, "Words", Fas.FileWord, typeof(WordsStatisticsTab), []),
            new(WordComparisonTabKey, "Word comparison", Fas.ScaleBalanced, typeof(WordComparisonTab), []),
            new(WritingAnalysisTabKey, "Writing analysis", Fas.SortAlphaDown, typeof(WritingAnalysisTab), []),
            new(StyleFingerprintTabKey, "Style fingerprint", Fas.Fingerprint, typeof(StyleFingerprintTab), []),
            new(QuestionsTabKey, "Questions", Fas.QuestionCircle, typeof(QuestionsTab), []),
        ]),
        new(MediaTabKey, "Media", Fas.PhotoVideo, null,
        [
            new(MediaStatisticsTabKey, "Media statistics", Fas.PhotoVideo, typeof(MediaStatisticsTab), []),
            new(VoiceStatsTabKey, "Voice/video messages", Fas.Microphone, typeof(VoiceMessageAnalysisTab), []),
            new(ForwardStatsTabKey, "Forwards", Fas.Share, typeof(ForwardsTab), []),
        ]),
        new(CallsTabKey, "Calls", Fas.Phone, typeof(CallStatisticsTab), []),
        new(EngagementTabKey, "Engagement", Fas.Heart, null,
        [
            new(ReactionStatsTabKey, "Reactions", Fas.Heart, typeof(ReactionStatisticsTab), []),
            new(RepliesTabKey, "Replies", Fas.Reply, typeof(ReplyStatisticsTab), []),
            new(EditStatsTabKey, "Edits", Fas.Edit, typeof(EditStatisticsTab), []),
        ]),
        new(TimeTabKey, "Time", Fas.CalendarAlt, null,
        [
            new(DateStatisticsTabKey, "Date statistics", Fas.CalendarDay, typeof(DateStatisticsTab), []),
            new(DayStartersTabKey, "Day starters / enders", Fas.Sun, typeof(DailyOpenerTab), []),
        ]),
        new(TrendsTabKey, "Trends", Fas.ArrowTrendUp, null,
        [
            new(VolumeTrendsTabKey, "Volume", Fas.ChartLine, typeof(VolumeTrendsTab), []),
            new(StyleTrendsTabKey, "Style & content", Fas.PenNib, typeof(StyleTrendsTab), []),
            new(RhythmTrendsTabKey, "Rhythm", Fas.HeartPulse, typeof(RhythmTrendsTab), []),
            new(RelationshipTrendsTabKey, "Relationship", Fas.PeopleArrows, typeof(RelationshipTrendsTab), []),
            new(ErasTrendsTabKey, "Eras", Fas.LayerGroup, typeof(ErasTrendsTab), []),
            new(YearOverYearTabKey, "Year over year", Fas.CalendarAlt, typeof(YearOverYearTab), []),
        ]),
        new(ConversationsTabKey, "Conversations", Fas.Comments, null,
        [
            new(SessionsTabKey, "Sessions", Fas.Comments, typeof(SessionStatisticsTab), []),
            new(SessionCompanionsTabKey, "Companions", Fas.UserGroup, typeof(SessionCompanionsTab), []),
            new(InitiativeTabKey, "Initiative", Fas.Flag, typeof(InitiativeTab), []),
            new(KillerReviverTabKey, "Killers & revivers", Fas.RotateRight, typeof(KillerReviverTab), []),
            new(MonologuesTabKey, "Monologues", Fas.User, typeof(MonologueTab), []),
            new(FollowUpsTabKey, "Follow-ups", Fas.CommentDots, typeof(FollowUpsTab), []),
            new(SynchronyTabKey, "Synchrony", Fas.UserClock, typeof(SynchronyTab), []),
            new(BalanceTabKey, "Balance", Fas.BalanceScale, typeof(BalanceTab), []),
        ]),
        new(InteractionsTabKey, "Interactions", Fas.ShareNodes, null,
        [
            new(InteractionNetworkTabKey, "Network", Fas.ShareNodes, typeof(InteractionNetworkTab), []),
            new(GroupStructureTabKey, "Communities", Fas.CircleNodes, typeof(GroupCommunitiesTab), []),
            new(GroupMentionsTabKey, "Mentions", Fas.At, typeof(GroupMentionsTab), []),
            new(GroupInvitesTabKey, "Invites", Fas.UserPlus, typeof(GroupInvitesTab), []),
            new(PairAnalysisTabKey, "Pairs", Fas.UserGroup, typeof(PairAnalysisTab), []),
            new(ReactionInsightsTabKey, "Reactions", Fas.Heart, typeof(ReactionInsightsTab), []),
        ]),
        new(InfluenceTabKey, "Influence", Fas.RankingStar, null,
        [
            new(InfluenceRankingTabKey, "Ranking", Fas.RankingStar, typeof(InfluenceTab), []),
            new(InfluenceTrendsTabKey, "Trends", Fas.ChartLine, typeof(InfluenceTrendsTab), []),
        ]),
        new(MessagesSearchingTabKey, "Message search", Fas.Envelope, typeof(MessagesSearchingTab), []),
        new(DebugTabKey, "Debug", Fas.Bug, typeof(DebugTab), []),
    ];

    /// <summary>Every tab that shows statistics, Debug left out; a chat shows those its kind and its data fill.</summary>
    public static int StatisticsTabsCount =>
        All.Where(tab => tab.Key != DebugTabKey).Sum(tab => Math.Max(1, tab.Children.Count));

    /// <summary>The tabs the one-row strip of the simple view shows, under the names it gives them.</summary>
    public static IReadOnlyList<StatTabPick> SimpleView { get; } =
    [
        new(OverviewTabKey),
        new(MembersTabKey, MembersRosterTabKey, "Members"),
        new(HighlightsTabKey),
        new(TextTabKey, WordsTabKey),
        new(MediaTabKey, MediaStatisticsTabKey, "Media"),
        new(CallsTabKey),
        new(EngagementTabKey, ReactionStatsTabKey),
        new(TimeTabKey, DateStatisticsTabKey, "Time"),
        new(TrendsTabKey, VolumeTrendsTabKey, "Over time"),
        new(ConversationsTabKey, InitiativeTabKey),
        new(InteractionsTabKey, InteractionNetworkTabKey),
        new(MessagesSearchingTabKey),
    ];

    // Saved Messages has one person: tabs that weigh one side against the other have no other side.
    private static readonly HashSet<string> TwoPersonTabKeys =
    [
        CallsTabKey, WordComparisonTabKey, StyleFingerprintTabKey, DayStartersTabKey, RelationshipTrendsTabKey,
        InitiativeTabKey, KillerReviverTabKey, MonologuesTabKey, FollowUpsTabKey, SynchronyTabKey, BalanceTabKey,
    ];

    /// <summary>With a null <paramref name="history"/>, every tab its data could fill.</summary>
    public static IReadOnlyList<StatTabDefinition> VisibleFor(DialogAnalysisResult? history, string? ownerUserId, bool showDebug)
    {
        bool isSavedMessages = history is not null && SavedMessages.Is(history, ownerUserId);
        string voiceTitle = VoiceLabels.For(history?.Configuration.MediaTypes ?? MediaTypeSet.Attachments).Tab;
        // A chat with a person offers a sub-tab even when it holds nothing, to say so; a bot, a group and the chat with
        // oneself leave it out.
        bool keepsEmptyViews = history is null || history.DialogKind == DialogKind.Private && !history.IsBotDialog && !isSavedMessages;
        return VisibleOf(
            All,
            tab => !(isSavedMessages && TwoPersonTabKeys.Contains(tab.Key)) && IsTabVisible(tab, history, keepsEmptyViews, showDebug),
            voiceTitle);
    }

    private static List<StatTabDefinition> VisibleOf(
        IEnumerable<StatTabDefinition> tabs, Func<StatTabDefinition, bool> isVisible, string voiceTitle) => tabs
        .Where(isVisible)
        .Select(tab => tab.Key == VoiceStatsTabKey ? tab with { Title = voiceTitle }
            : tab.Children.Count == 0 ? tab
            : tab with { Children = VisibleOf(tab.Children, isVisible, voiceTitle) })
        .Where(tab => tab.ComponentType is not null || tab.Children.Count > 0)
        .ToList();

    private static bool IsTabVisible(StatTabDefinition tab, DialogAnalysisResult? history, bool keepsEmptyViews, bool showDebug) => tab.Key switch
    {
        MembersTabKey or InteractionsTabKey or SessionCompanionsTabKey => history?.DialogKind == DialogKind.Group,
        InfluenceTabKey => history?.DialogKind == DialogKind.Group
                           && (history.Tells(SourceData.ReplyLinks) || history.Tells(SourceData.Reactions)),
        CallsTabKey => history?.HasCallViews ?? true,
        QuestionsTabKey => keepsEmptyViews || history?.Questions.TotalQuestions > 0,
        VoiceStatsTabKey => keepsEmptyViews || history?.WholeDialogStatistics.VoiceMessageAnalysis.TotalVoiceAndVideoMessagesCount > 0,
        ForwardStatsTabKey => history is null || history.Forwards is { } forwards && (keepsEmptyViews || forwards.HasForwards),
        ReactionStatsTabKey => history is null
                               || history.WholeDialogStatistics.ReactionStatistics is { } reactions && (keepsEmptyViews || reactions.TotalReactions > 0),
        // The response time between turns needs a second author.
        RepliesTabKey => history is null || !ComparisonColumns.HasOneParticipant(history.UsersStatistics)
                         || history.WholeDialogStatistics.ReplyStatistics is { } replies && (keepsEmptyViews || replies.TotalReplies > 0),
        EditStatsTabKey => history?.Tells(SourceData.Edits) ?? true,
        InteractionNetworkTabKey or GroupStructureTabKey => history?.Tells(SourceData.ReplyLinks) ?? true,
        GroupMentionsTabKey => history?.InteractionNetwork.MentionEdges.Count > 0,
        GroupInvitesTabKey => history?.Tells(SourceData.RosterJoins) == true && history.InviteGraph.Edges.Count > 0,
        ReactionInsightsTabKey => history?.Tells(SourceData.Reactions) == true
                                  && history.InteractionNetwork.AttributedReactions >= StatisticsDisplayConstants.Interactions.MinAttributedReactionsForSubTab,
        // A bot answers on demand, so the conversation dynamics say nothing about it.
        ConversationsTabKey or DayStartersTabKey or RelationshipTrendsTabKey => history?.IsBotDialog != true,
        DebugTabKey => showDebug,
        _ => true,
    };
}
