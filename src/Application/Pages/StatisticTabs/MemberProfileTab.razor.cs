using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class MemberProfileTabComponent : StatisticsTabBase, IGroupOnlyTab
{
    protected string NoRepliesSentText => ShownPeriod.IsAllTime
        ? "This member hasn't replied to anyone."
        : $"This member replied to no one {ShownPeriod.InPeriod}.";

    protected string NoRepliesReceivedText => ShownPeriod.IsAllTime
        ? "No one has replied to this member."
        : $"No one replied to this member {ShownPeriod.InPeriod}.";

    protected string NoCompanionsText => ShownPeriod.IsAllTime
        ? "This member shares no conversations with other members."
        : $"This member shared no conversations with other members {ShownPeriod.InPeriod}.";

    protected string NoWordsText => $"This member wrote no words {ShownPeriod.InPeriodOr("in the loaded history")}.";

    protected string NoEmojiText => $"This member used no emoji {ShownPeriod.InPeriodOr("in the loaded history")}.";

    protected string NoMessagesText => $"This member wrote nothing {ShownPeriod.InPeriodOr("in the loaded history")}.";

    // Below ChartHeights.Radar, which the chat's clock in Synchrony takes: here one member's clock is one card of many.
    protected const int HourClockHeightPx = 320;

    public sealed record InteractionRow(string UserId, string Name, int Count);

    public sealed record CompanionRow(string UserId, string Name, int SharedSessions);

    public sealed record WordRow(string Word, int Count);

    public sealed record EmojiRow(string Emoji, int Count);

    public sealed record MemberProfileView(
        int Messages,
        double Share,
        int Words,
        int MediaFiles,
        int ActiveDays,
        DateTime FirstMessage,
        DateTime LastMessage,
        int ReceivedReactions,
        int ReceivedReplies,
        int Reach,
        IReadOnlyList<string> TopReactions,
        IReadOnlyList<InteractionRow> RepliesTo,
        IReadOnlyList<InteractionRow> RepliedBy,
        IReadOnlyList<CompanionRow> Companions,
        IReadOnlyList<WordRow> TopWords,
        IReadOnlyList<EmojiRow> TopEmojis,
        double? QuestionRate,
        double? MeanMessageLength,
        HourClock HourActivity)
    {
        public string QuestionRateText => QuestionRate is { } rate ? NumberFormat.PercentValue(rate) : Placeholder.Missing;

        public string MeanMessageLengthText =>
            MeanMessageLength is { } length ? NumberFormat.Average(length) : Placeholder.Missing;

        public string? MeanMessageLengthUnit => MeanMessageLength is null ? null : "chars";
    }

    protected string? SelectedMemberId { get; set; }

    /// <summary>The member the page's address names.</summary>
    [CascadingParameter(Name = CascadeNames.ProfileMemberId)]
    public string? RequestedMemberId { get; set; }

    [CascadingParameter(Name = CascadeNames.MemberProfileLinks)]
    public MemberProfileLinks? ProfileLinks { get; set; }

    // Applied once per change: re-applying on every render would undo a list pick before the address catches up.
    private string? _appliedRequestedMemberId;

    protected void OnMemberPicked(string? memberId)
    {
        if (string.IsNullOrEmpty(memberId) || memberId == SelectedMemberId)
            return;

        SelectedMemberId = memberId;
        ContextPanel.Close();
        ProfileLinks?.ReportPicked(memberId);
    }

    protected MemberProfileView? Profile =>
        GetOrCompute($"{nameof(Profile)}:{SelectedMemberId}", BuildProfile);

    private string MemberColor => UserColorsPalette.ShownMemberColors(GetUserColorMap(), [SelectedMemberId])[0];

    private UserMessagesStatistics? SelectedMember => SelectedMemberId is null
        ? null
        : UsersStatistics.FirstOrDefault(user => ResolveMemberId(user) == SelectedMemberId);

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        string? shownMemberId = SelectedMemberId;
        var options = MemberOptions;
        if (RequestedMemberId != _appliedRequestedMemberId)
        {
            _appliedRequestedMemberId = RequestedMemberId;
            if (options.Any(option => option.Id == RequestedMemberId))
                SelectedMemberId = RequestedMemberId;
        }

        SelectedMemberId = MemberOption.KeptOrFirst(options, SelectedMemberId);

        if (SelectedMemberId != shownMemberId)
            ContextPanel.Close();
    }

    protected ConversationTarget? FirstMessageTarget => GetOrCompute($"{nameof(FirstMessageTarget)}:{SelectedMemberId}", () =>
        ContextReadingFrom(MemberMessageIds.FirstId, "First message"));

    protected ConversationTarget? LastMessageTarget => GetOrCompute($"{nameof(LastMessageTarget)}:{SelectedMemberId}", () =>
        ContextAt(MemberMessageIds.LastId, "Last message"));

    protected RenderFragment? FirstMessageLink => ContextLink(FirstMessageTarget);

    protected RenderFragment? LastMessageLink => ContextLink(LastMessageTarget);

    private (string? FirstId, string? LastId) MemberMessageIds =>
        GetOrCompute($"{nameof(MemberMessageIds)}:{SelectedMemberId}", FindMemberMessageIds);

    private (string? FirstId, string? LastId) FindMemberMessageIds()
    {
        if (SelectedMemberId is null)
            return (null, null);

        Message? first = null;
        Message? last = null;
        foreach (var message in Statistics.Messages)
        {
            if (message.FromId != SelectedMemberId)
                continue;

            if (first is null || MessageOrder.Sent.Compare(message, first) < 0)
                first = message;
            if (last is null || MessageOrder.Sent.Compare(message, last) > 0)
                last = message;
        }

        return (first?.MessageId, last?.MessageId);
    }

    private MemberProfileView? BuildProfile()
    {
        if (SelectedMember is not { } member)
            return null;

        var id = ResolveMemberId(member);
        var influence = Statistics.Influence.ResultByUserId.GetValueOrDefault(id);
        return new MemberProfileView(
            Messages: member.CountStatistics.MessagesCount,
            Share: Statistics.MessageShareOf(member),
            Words: member.CountStatistics.WordsCount,
            MediaFiles: member.MediaStatistics.TotalMediaCount,
            ActiveDays: member.DateStatistics.DaysWithMessages,
            FirstMessage: member.DateStatistics.FirstMessageDay,
            LastMessage: member.DateStatistics.LastMessageDay,
            ReceivedReactions: influence?.ReceivedReactions ?? 0,
            ReceivedReplies: influence?.ReceivedReplies ?? 0,
            Reach: influence?.Reach ?? 0,
            TopReactions: TopReactionsOf(influence),
            RepliesTo: TopReplyPartners(id, outgoing: true),
            RepliedBy: TopReplyPartners(id, outgoing: false),
            Companions: TopCompanionsOf(id),
            TopWords: TopWordsOf(member.WordsStatistics),
            TopEmojis: TopEmojisOf(member.WordsStatistics),
            QuestionRate: member.QuestionStatistics.QuestionsPercentage,
            MeanMessageLength: member.CountStatistics.MeanMessageLength,
            HourActivity: new HourClock(
                [new HourClockSeries(ResolveMemberName(member), MemberColor, HourClock.SharesOf(member.DateStatistics))],
                Lines: []));
    }

    private static List<string> TopReactionsOf(InfluenceUserResult? influence) => influence is null
        ? []
        : [.. influence.TopReceivedReactions
            .Select(reaction => ReactionLabel.WithCount(reaction.Emoji, reaction.IsCustomEmoji, reaction.Count))];

    private List<InteractionRow> TopReplyPartners(string id, bool outgoing) =>
    [
        .. Statistics.InteractionNetwork.ReplyEdges
            .Where(edge => (outgoing ? edge.FromUserId : edge.ToUserId) == id)
            .OrderByDescending(edge => edge.Count)
            .Take(StatisticsDisplayConstants.TopLists.Rows)
            .Select(edge => (PartnerId: outgoing ? edge.ToUserId : edge.FromUserId, edge.Count))
            .Select(partner => new InteractionRow(partner.PartnerId, ResolveUserName(partner.PartnerId), partner.Count)),
    ];

    private List<CompanionRow> TopCompanionsOf(string id) =>
    [
        .. (Statistics.SessionCoAttendance.TopCompanionsByUserId.GetValueOrDefault(id) ?? [])
            .Take(StatisticsDisplayConstants.TopLists.Rows)
            .Select(companion => new CompanionRow(companion.UserId, ResolveUserName(companion.UserId), companion.SharedSessions)),
    ];

    private List<WordRow> TopWordsOf(WordsStatistics words) =>
    [
        .. words.WordsCounts
            .WhereShown(ShowCommonWords, CommonWords)
            .Where(word => word.Word.Length >= StatisticsConstants.Words.DefaultMinWordLength)
            .Take(StatisticsDisplayConstants.TopLists.Rows)
            .Select(word => new WordRow(word.Word, word.Count)),
    ];

    private static List<EmojiRow> TopEmojisOf(WordsStatistics words) =>
        [.. words.EmojisCounts.Take(StatisticsDisplayConstants.TopLists.Rows).Select(emoji => new EmojiRow(emoji.Emoji, emoji.Count))];
}
