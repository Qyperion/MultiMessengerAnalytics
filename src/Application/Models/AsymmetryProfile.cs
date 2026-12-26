using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="Note">Said next to a metric where more is not better, so its bar does not read as a lead.</param>
public sealed record AsymmetryMetric(string Label, TableStatItem Source, string? Note = null);

/// <param name="Ratio">The first participant's number over the second's, as in the "×" column of the source table.</param>
/// <param name="RatioText">That column's own text for the row.</param>
public sealed record AsymmetryRow(
    string Label, string? Note, string FirstValue, string SecondValue, double Ratio, string RatioText)
{
    public bool TowardFirst => Ratio >= 1;

    public string TimesMore => NumberFormat.Times(TowardFirst ? Ratio : 1 / Ratio);

    /// <summary>The two read as level: the label says "1.00×", so the row takes no side.</summary>
    public bool IsEven => TimesMore == NumberFormat.Times(1);

    /// <summary>Doublings away from 1×, positive toward the first participant: 2× and 0.5× reach equally far. A
    /// ratio past the axis stops at its end.</summary>
    public double Reach(double axisDoublings) => Math.Clamp(Math.Log2(Ratio), -axisDoublings, axisDoublings);

    public bool IsCutAt(double axisDoublings) => Math.Abs(Math.Log2(Ratio)) > axisDoublings;
}

/// <summary>The "×" of a two-person chat's tables on one scale: which of the two does more of what, and how many
/// times more.</summary>
public sealed record AsymmetryProfile(string FirstName, string SecondName, IReadOnlyList<AsymmetryRow> Rows)
{
    /// <summary>Null unless exactly two people take part. A metric one side has none of, or whose "×" is a dash, has no
    /// ratio to draw.</summary>
    public static AsymmetryProfile? Of(IEnumerable<AsymmetryMetric> metrics, IEnumerable<UserMessagesStatistics> users)
    {
        if (users.Participants().Take(3).ToArray() is not [var first, var second])
            return null;

        return new(
            GroupPresentationContext.ResolveMemberName(first),
            GroupPresentationContext.ResolveMemberName(second),
            [
                .. metrics.Select(metric => RowOf(metric, first, second)).OfType<AsymmetryRow>(),
            ]);
    }

    private static AsymmetryRow? RowOf(AsymmetryMetric metric, UserMessagesStatistics first, UserMessagesStatistics second)
    {
        if (metric.Source.Magnitude is not { } magnitude
            || magnitude(first) is not { } numerator
            || magnitude(second) is not { } denominator
            || !(numerator > 0 && denominator > 0)
            || !double.IsFinite(numerator / denominator)
            || ParticipantRatio.Format(metric.Source, first, second) is ParticipantRatio.NotComparable)
            return null;

        return new(
            metric.Label,
            metric.Note,
            metric.Source.ValueFunc(first),
            metric.Source.ValueFunc(second),
            numerator / denominator,
            ParticipantRatio.Format(metric.Source, first, second));
    }
}

public static class AsymmetryMetrics
{
    public const string SlowerNote = "longer = slower";

    /// <param name="toTheSecond">Whether the message times carry their seconds.</param>
    public static IReadOnlyList<AsymmetryMetric> Of(ResponseLatencyStatistics latency, bool toTheSecond) =>
    [
        new("Messages", PairStatRows.Messages),
        new("Characters", PairStatRows.Chars),
        new("Average message length", PairStatRows.AverageMessageLength),
        new("Long messages %", PairStatRows.LongShare),
        new("Micro messages %", PairStatRows.MicroShare),
        new("Distinct words", PairStatRows.DistinctWords()),
        new("Media files", PairStatRows.TotalMediaFiles),
        new("Stickers", PairStatRows.MediaCount(MediaType.Sticker)),
        new("Links", PairStatRows.Links),
        new("Forwarded %", PairStatRows.ForwardedShare),
        new("Explicit replies %", PairStatRows.ReplyShare),
        new("Median response", PairStatRows.MedianTurnResponse(latency, toTheSecond), SlowerNote),
        new("Reactions received", PairStatRows.ReactionsReceived),
        new("Edited %", PairStatRows.EditShare),
        new("Calls started", PairStatRows.TotalCalls),
        new("Stretching messages %", PairStatRows.StretchingShare),
        new("Multi-dots", PairStatRows.MultiDots),
    ];
}
