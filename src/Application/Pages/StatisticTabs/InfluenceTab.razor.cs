using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

/// <summary>Not offered when the source tells neither replies nor reactions.</summary>
public class InfluenceTabComponent : StatisticsTabBase, IGroupOnlyTab
{
    protected InfluenceStatistics Influence => Statistics.Influence;

    protected int TotalReceivedReactions => Influence.TotalReceivedReactions;
    protected int TotalReceivedReplies => Influence.TotalReceivedReplies;

    protected InfluenceUserResult? TopMember =>
        Influence.UsersResults is [{ ReceivedEngagement: > 0 } top, ..] ? top : null;

    protected string TopMemberName => NameOf(TopMember);

    private EfficientMember? MostEfficientMember => GetOrCompute(nameof(MostEfficientMember), FindMostEfficientMember);

    protected string MostEfficientMemberName => NameOf(MostEfficientMember?.Member);

    private static string NameOf(InfluenceUserResult? member) =>
        member is null ? Placeholder.Missing : MemberDisplayName.OfResult(member.Username, member.UserId);

    /// <summary>The table may fold this member into Others, where no rate is shown.</summary>
    protected string? MostEfficientMemberRate =>
        MostEfficientMember is { } efficient ? $"{NumberFormat.Decimal2(efficient.Rate * RateMessages)} per 100 messages" : null;

    private const int MinMessagesForEngagementRate = StatisticsDisplayConstants.Influence.MinMessagesForEngagementRate;

    private const int TopReactionsColumnCount = 3;

    // Per message, most members draw a few hundredths: per hundred, the column tells them apart.
    private const double RateMessages = 100;

    protected const string IntroMessage = "Influence is engagement received, not produced.";

    protected string IntroDetails => $"Members are ranked by the {ReceivedEngagement.Listed} the group sent their way."
        + (TellsReplies && TellsReactions
            ? " Reactions do not count toward members reached"
              + (AppState.Services.DataProvider?.Profile.UnattributedReactions is null ? "." : ": not every reaction says who left it.")
            : "");

    protected string BreakdownCaption => ReceivedEngagement.RankedByCaption;

    protected string NoEngagementText => ReceivedEngagement.NoMemberReceivedText;

    private string PerHundredMessagesHint => ReceivedEngagement.PerHundredMessagesHint(MinMessagesForEngagementRate);

    private string TopReactionsHint =>
        $"The emoji a member most often draws (custom emoji show as {ReactionLabel.CustomEmojiGlyph})."
        + (FoldsMembers(ReceivedEngagementOf) ? " Like the per-member columns, it shows — on the folded Others row." : string.Empty);

    protected GroupBreakdown InfluenceBreakdown => BuildBreakdown(
        nameof(InfluenceBreakdown),
        rankMetric: ReceivedEngagementOf,
        columns:
        [
            .. ShownIf(TellsReactions,
                BreakdownColumn.Sum("Reactions", user => ResultOf(user)?.ReceivedReactions ?? 0, blankWhenZero: true),
                new BreakdownColumn("Top reactions", members => members.Count == 1 ? FormatTopReactions(ResultOf(members[0])) : Placeholder.Missing,
                    Hint: TopReactionsHint)),
            .. ShownIf(TellsReplies,
                BreakdownColumn.Sum("Replies", user => ResultOf(user)?.ReceivedReplies ?? 0, blankWhenZero: true),
                BreakdownColumn.PerMemberCount("Members reached", user => ResultOf(user)?.Reach ?? 0, HintOf(MetricKey.MembersReached))),
            BreakdownColumn.PerMember("Per 100 messages", user => EngagementRateOf(user) * RateMessages, NumberFormat.Decimal2,
                PerHundredMessagesHint),
        ]);

    private static string FormatTopReactions(InfluenceUserResult? result)
    {
        if (result is null || result.TopReceivedReactions.Count == 0)
            return Placeholder.Missing;

        return string.Join(" · ", result.TopReceivedReactions
            .Take(TopReactionsColumnCount)
            .Select(reaction => ReactionLabel.WithCount(reaction.Emoji, reaction.IsCustomEmoji, reaction.Count)));
    }

    private double? EngagementRateOf(UserMessagesStatistics user)
    {
        var sent = user.CountStatistics.MessagesCount;
        if (sent < MinMessagesForEngagementRate)
            return null;
        return (ResultOf(user)?.ReceivedEngagement ?? 0) / (double)sent;
    }

    private EfficientMember? FindMostEfficientMember() =>
        UsersStatistics
            .Select(user => ResultOf(user) is { } member && EngagementRateOf(user) is { } rate and > 0 ? new EfficientMember(member, rate) : null)
            .OfType<EfficientMember>()
            .MaxBy(entry => entry.Rate);

    private sealed record EfficientMember(InfluenceUserResult Member, double Rate);

    private double ReceivedEngagementOf(UserMessagesStatistics user) => ResultOf(user)?.ReceivedEngagement ?? 0;

    private InfluenceUserResult? ResultOf(UserMessagesStatistics user) =>
        Influence.ResultByUserId.GetValueOrDefault(ResolveMemberId(user));
}
