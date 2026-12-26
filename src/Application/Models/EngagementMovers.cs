using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

namespace MultiMessengerAnalytics.Application.Models;

public sealed record EngagementMover(
    string UserId, string Name, int Previous, int Latest, DateTime PreviousStart, DateTime LatestStart)
{
    public int Delta => Latest - Previous;
}

/// <summary>Only the last two whole periods compare: a period still going on reads as a drop, a partial first one as a
/// rise.</summary>
public sealed record EngagementMovers(EngagementMover? Rising, EngagementMover? Cooling)
{
    // One lucky period should not crown an otherwise-quiet member, so a member is a candidate only from this total up.
    private const int MinEngagementForTrend = 10;

    // A few replies or reactions, or a small share of what the member already drew, is how much any two periods differ.
    private const int MinMoveEngagement = 5;
    private const double MinMoveShareOfSmaller = 0.5;

    public static EngagementMovers None { get; } = new(Rising: null, Cooling: null);

    /// <param name="series">Aligned on one period axis.</param>
    public static EngagementMovers Of(IReadOnlyList<InfluenceTrendSeries> series, TrendPeriodGrouping grouping, CoveredDays covered)
    {
        if (LastTwoWholePeriods(series, grouping, covered) is not { } periods)
            return None;

        var movers = series
            .Where(member => member.Points.Sum(point => point.ReceivedEngagement) >= MinEngagementForTrend)
            .Select(member =>
            {
                var previous = member.Points[periods.Previous];
                var latest = member.Points[periods.Latest];
                return new EngagementMover(
                    member.UserId, MemberDisplayName.Of(member.Name, member.UserId),
                    previous.ReceivedEngagement, latest.ReceivedEngagement, previous.PeriodStart, latest.PeriodStart);
            })
            .Where(IsMarked)
            .ToList();

        return new EngagementMovers(
            movers.Where(mover => mover.Delta > 0)
                .OrderByDescending(mover => mover.Delta)
                .ThenBy(mover => mover.UserId, StringComparer.Ordinal)
                .FirstOrDefault(),
            movers.Where(mover => mover.Delta < 0)
                .OrderBy(mover => mover.Delta)
                .ThenBy(mover => mover.UserId, StringComparer.Ordinal)
                .FirstOrDefault());
    }

    private static (int Previous, int Latest)? LastTwoWholePeriods(
        IReadOnlyList<InfluenceTrendSeries> series, TrendPeriodGrouping grouping, CoveredDays covered)
    {
        IReadOnlyList<InfluenceTrendPoint> axis = series.FirstOrDefault()?.Points ?? [];
        int latest = axis.Count - 1;
        while (latest >= 0 && PartialPeriods.Of(axis[latest].PeriodStart, grouping, covered) is { LacksItsEnd: true })
            latest--;

        int previous = latest - 1;
        return previous >= 0 && IsWhole(axis[previous]) && IsWhole(axis[latest]) ? (previous, latest) : null;

        bool IsWhole(InfluenceTrendPoint point) => PartialPeriods.Of(point.PeriodStart, grouping, covered) is null;
    }

    // Nothing in one of the two periods leaves only the absolute floor: 0 → 7 is a rise, 16 → 0 a fall.
    private static bool IsMarked(EngagementMover mover)
    {
        int move = Math.Abs(mover.Delta);
        return move >= MinMoveEngagement && move >= MinMoveShareOfSmaller * Math.Min(mover.Previous, mover.Latest);
    }
}
