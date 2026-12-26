using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>MedianResponse is null below ResponseLatency.MinTurnsForMedian answered turns; the reply counts are null
/// when the source does not tell what a reply answers.</summary>
public sealed record OwnerInGroup(
    int Messages, double Share, int Rank, int RankedMembersCount,
    int? RepliesSent, int? RepliesReceived, TimeSpan? MedianResponse, int TurnsCount)
{
    public const int MinMessages = 10;

    public static OwnerInGroup? Of(DialogAnalysisResult statistics, IReadOnlyList<LeaderboardRow> leaderboard, string? ownerId)
    {
        ArgumentNullException.ThrowIfNull(statistics);
        ArgumentNullException.ThrowIfNull(leaderboard);

        if (string.IsNullOrEmpty(ownerId)
            || leaderboard.FirstOrDefault(row => row.UserId == ownerId) is not { } row
            || row.Messages < MinMessages)
            return null;

        var network = statistics.InteractionNetwork;
        var latency = statistics.ResponseLatency.ResultByUserId.GetValueOrDefault(ownerId);
        bool tellsReplies = statistics.Tells(SourceData.ReplyLinks);
        return new OwnerInGroup(
            row.Messages, row.Share, row.Rank, leaderboard.Count,
            tellsReplies ? network.RepliesSentByUserId.GetValueOrDefault(ownerId) : null,
            tellsReplies ? network.RepliesReceivedByUserId.GetValueOrDefault(ownerId) : null,
            latency?.MedianResponse,
            latency?.TurnsCount ?? 0)
        {
            TimesToTheSecond = statistics.Tells(SourceData.Seconds),
        };
    }

    public bool TimesToTheSecond { get; init; } = true;

    public string ShareCaption => $"{NumberFormat.Percent(Share)} of all";

    public string RankText => $"{NumberFormat.Integer(Rank)} of {NumberFormat.Integer(RankedMembersCount)}";

    public string MedianResponseText => MedianResponse.FormatTurnGap(TimesToTheSecond);

    public string TurnsCaption => $"over {NumberFormat.Quantity(TurnsCount, "turn")}";
}
