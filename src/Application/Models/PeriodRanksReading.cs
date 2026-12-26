using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>The notes over a chart of places by period, for a chat's members and for Global's chats alike.</summary>
public static class PeriodRanksReading
{
    private const int MinPeriods = 2;

    private static string QuietVolume => NumberFormat.Integer(StatisticsDisplayConstants.Trends.LowVolumeMessagesThreshold);

    /// <param name="whole">Where a period's messages are counted: "the whole group".</param>
    /// <returns>Null when the places can be drawn.</returns>
    public static string? Unavailable(PeriodRanks ranks, string whole)
    {
        int periods = ranks.Periods.Count;
        return periods < MinPeriods
            ? $"Places need at least two periods with {QuietVolume} messages or more in {whole}, and this view has "
              + $"{(periods == 0 ? "none" : "one")}. Try another granularity above."
            : null;
    }

    /// <param name="lines">What a line is and whose place #1 is, as whole sentences.</param>
    /// <param name="ranked">Who a period orders: "the members".</param>
    public static string Of(PeriodRanks ranks, string lines, string whole, string ranked)
    {
        string reading = lines;
        if (ranks.QuietRuns.Count > 0)
            reading += $" Shaded: periods with fewer than {QuietVolume} messages in {whole} — a handful of messages would "
                + $"order {ranked} at random, so they have no places.";
        if (ranks.NeedsWindow)
            reading += $" Showing the last {NumberFormat.Integer(StatisticsDisplayConstants.Trends.RankedPeriodsWindow)} of "
                + $"{NumberFormat.Integer(ranks.Periods.Count)} periods — drag the slider under the chart to see earlier ones.";
        return reading;
    }
}
