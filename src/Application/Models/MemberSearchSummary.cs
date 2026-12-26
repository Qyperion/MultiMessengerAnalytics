using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Where the found member stands in the shown period: the place and the messages of "Member leaderboard".</summary>
public sealed record MemberSearchSummary(string Facts, string? ProfileUrl)
{
    public static MemberSearchSummary? Of(
        DialogAnalysisResult shown, AnalysisPeriod period, string? memberId, MemberProfileLinks? profileLinks)
    {
        ArgumentNullException.ThrowIfNull(shown);
        ArgumentNullException.ThrowIfNull(period);

        if (memberId is null)
            return null;

        var member = new GroupPresentationContext(shown)
            .RankedMembers(nameof(MemberSearchSummary), ranked => ranked)
            .FirstOrDefault(ranked => ranked.Statistics.MemberId == memberId);

        return member is { Messages: > 0 }
            ? new MemberSearchSummary(
                $"#{NumberFormat.Integer(member.Rank)} · {NumberFormat.Quantity(member.Messages, "message")}",
                profileLinks?.UrlFor(memberId))
            : new MemberSearchSummary($"No messages in {period.InSentence}", null);
    }
}
