using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Rows that a tab's table and the asymmetry profile both show: one definition, so the two cannot drift.</summary>
public static class PairStatRows
{
    public static TableStatItem Messages { get; } = TableStatItem.Count("Messages", s => s.CountStatistics.MessagesCount);

    public static TableStatItem Chars { get; } = TableStatItem.Count("Characters", s => s.CountStatistics.CharsCount);

    public static TableStatItem ForwardedShare { get; } =
        TableStatItem.Measure("Forwarded %", s => s.CountStatistics.ForwardedShare, NumberFormat.Percent);

    public static TableStatItem MicroShare { get; } =
        TableStatItem.Measure("Micro %", s => s.CountStatistics.MicroMessagesPercentage, NumberFormat.PercentValue);

    public static TableStatItem LongShare { get; } =
        TableStatItem.Measure("Long %", s => s.CountStatistics.LongMessagesPercentage, NumberFormat.PercentValue);

    public static TableStatItem AverageMessageLength { get; } =
        TableStatItem.Measure("Average", s => s.CountStatistics.MeanMessageLength, NumberFormat.Average);

    public static TableStatItem DistinctWords(string? hint = null) =>
        TableStatItem.Count("Distinct words", s => s.CountStatistics.VocabularyDiversity, tooltip: hint);

    public static TableStatItem MediaCount(MediaType type) =>
        TableStatItem.Count(MediaTypeLabels.Plural(type), stats => stats.MediaStatistics.CountOf(type));

    public static TableStatItem TotalMediaFiles { get; } =
        TableStatItem.Count("Total media files", stats => stats.MediaStatistics.TotalMediaCount);

    public static TableStatItem Links { get; } =
        TableStatItem.Count(MediaTypeLabels.LinksNotCountedAsMedia, stats => stats.MediaStatistics.LinksCount);

    public static TableStatItem ReplyShare { get; } = new(
        "Reply %",
        stats => stats.ReplyStatistics is { } replies ? NumberFormat.PercentValue(replies.ReplyPercentage) : Placeholder.Missing,
        Magnitude: stats => stats.ReplyStatistics?.ReplyPercentage);

    /// <param name="toTheSecond">Whether the message times carry their seconds.</param>
    public static TableStatItem MedianTurnResponse(ResponseLatencyStatistics latency, bool toTheSecond) => new(
        "Median response",
        stats => (latency.ResultByUserId.GetValueOrDefault(stats.MemberId)?.MedianResponse).FormatTurnGap(toTheSecond),
        Magnitude: stats => latency.ResultByUserId.GetValueOrDefault(stats.MemberId)?.MedianResponse?.TotalMinutes,
        IsDuration: true);

    public static TableStatItem ReactionsReceived { get; } = new(
        "Reactions received",
        stats => stats.ReactionStatistics is { } reactions ? NumberFormat.Integer(reactions.TotalReactions) : Placeholder.Missing,
        Magnitude: stats => stats.ReactionStatistics?.TotalReactions);

    public static TableStatItem EditShare { get; } = new(
        "Edit %",
        stats => stats.EditStatistics is { } edits ? NumberFormat.PercentValue(edits.EditPercentage) : Placeholder.Missing,
        Magnitude: stats => stats.EditStatistics?.EditPercentage);

    public static TableStatItem TotalCalls { get; } =
        TableStatItem.Count("Total calls", stats => stats.CallStatistics.TotalCallsCount);

    public static TableStatItem StretchingShare { get; } = TableStatItem.Measure(
        "Stretching messages %",
        stats => stats.WritingAnalysis.MessagesPattern.StretchingMessagesPercentage,
        NumberFormat.PercentValue,
        "Share of messages with text besides links that stretch a letter 3+ times in a row.");

    public static TableStatItem MultiDots { get; } =
        TableStatItem.Count("Multi-dots (...)", stats => stats.WritingAnalysis.MessagesPattern.Fingerprint.MultiDotsCount);
}
