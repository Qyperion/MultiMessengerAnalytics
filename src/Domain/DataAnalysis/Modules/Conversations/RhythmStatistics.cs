using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

using static MultiMessengerAnalytics.Domain.DataAnalysis.StatisticsConstants.Rhythm;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

/// <summary>
/// How the authored messages spread over time. Within a day: the burstiness of the pauses whose two messages fall on one
/// statistics day — −1 for an even rhythm, 0 for a random stream, +1 for runs of messages with long quiet stretches between
/// them, corrected for a short series (Kim &amp; Jo 2016) — so the night does not inflate it; null below
/// <see cref="StatisticsConstants.Rhythm.MinGaps"/> such pauses. Across days: the statistics days with messages between
/// the first and the last of them, and the breaks of at least <see cref="StatisticsConstants.Rhythm.LongBreakDays"/> days
/// without a message.
/// </summary>
public sealed class RhythmStatistics
{
    public double? BurstinessWithinDay { get; }

    public int DaysWithMessages { get; private set; }

    /// <summary>From the first day with a message to the last, both included; 0 without messages.</summary>
    public int SpanDays { get; }

    public int LongBreaksCount { get; private set; }

    /// <summary>The days without a message inside the long breaks.</summary>
    public int LongBreaksDays { get; private set; }

    public double? DaysWithMessagesShare => SpanDays > 0 ? (double)DaysWithMessages / SpanDays : null;

    public double? LongBreaksShare => SpanDays > 0 ? (double)LongBreaksDays / SpanDays : null;

    public RhythmStatistics(IEnumerable<Message> messages, DayBoundary dayBoundary)
    {
        var moments = messages
            .Where(message => message.IsAuthored)
            .Select(message => message.Date)
            .Order()
            .ToList();

        List<double> gapsWithinDay = [];
        DateTime? previousDay = null;
        for (int index = 0; index < moments.Count; index++)
        {
            DateTime day = dayBoundary.DayOf(moments[index]);
            if (day == previousDay)
            {
                gapsWithinDay.Add((moments[index] - moments[index - 1]).TotalSeconds);
                continue;
            }

            DaysWithMessages++;
            if (previousDay is { } earlier)
                CountBreak((day - earlier).Days - 1);
            previousDay = day;
        }

        SpanDays = moments.Count > 0 ? (dayBoundary.DayOf(moments[^1]) - dayBoundary.DayOf(moments[0])).Days + 1 : 0;
        BurstinessWithinDay = BurstinessOf(gapsWithinDay);
    }

    private void CountBreak(int silentDays)
    {
        if (silentDays < LongBreakDays)
            return;

        LongBreaksCount++;
        LongBreaksDays += silentDays;
    }

    public static RhythmBand BandOf(double burstiness) => burstiness switch
    {
        < EvenBelow => RhythmBand.FairlyEven,
        > SharpAbove => RhythmBand.SharpBursts,
        _ => RhythmBand.Bursts,
    };

    private static double? BurstinessOf(List<double> gaps)
    {
        if (gaps.Count < MinGaps)
            return null;

        double mean = gaps.Average();
        if (mean <= 0)
            return null;

        double deviation = Math.Sqrt(gaps.Sum(gap => (gap - mean) * (gap - mean)) / gaps.Count);
        double ratio = deviation / mean;
        double rootAbove = Math.Sqrt(gaps.Count + 1);
        double rootBelow = Math.Sqrt(gaps.Count - 1);

        return (rootAbove * ratio - rootBelow) / ((rootAbove - 2) * ratio + rootBelow);
    }
}
