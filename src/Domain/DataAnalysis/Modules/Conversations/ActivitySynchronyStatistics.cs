using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

public sealed class ActivitySynchronyStatistics
{
    public IReadOnlyList<HourlyActivityOverlap> ByHour { get; } = [];

    /// <summary>The all-user minimum collapses toward 0 as members grow; prefer <see cref="MeanPairwiseSyncScore"/>
    /// for groups.</summary>
    public double OverallSyncScore { get; }

    /// <summary>0..1; equals <see cref="OverallSyncScore"/> for two users.</summary>
    public double MeanPairwiseSyncScore { get; }

    public HourlyActivityOverlap? MostSharedHour { get; }

    public IReadOnlyDictionary<string, IReadOnlyList<int>> TopActiveHoursByUser { get; }

    public ActivitySynchronyStatistics(IReadOnlyCollection<Message> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);

        var perUserHourCounts = BuildPerUserHourCounts(messages);
        TopActiveHoursByUser = BuildTopActiveHours(perUserHourCounts);

        if (perUserHourCounts.Count < 2)
            return;

        var perUserNormalized = NormalizePerUser(perUserHourCounts);

        ByHour = BuildHourlyOverlap(perUserNormalized);
        OverallSyncScore = ByHour.Sum(h => h.OverlapScore);
        MeanPairwiseSyncScore = ComputeMeanPairwiseOverlap(perUserNormalized);
        MostSharedHour = ByHour.Where(h => h.OverlapScore > 0).MaxBy(h => h.OverlapScore);
    }

    private static double ComputeMeanPairwiseOverlap(IReadOnlyDictionary<string, double[]> perUserNormalized)
    {
        var distributions = perUserNormalized.Values.ToList();
        double overlapSum = 0;
        int pairCount = 0;
        for (int i = 0; i < distributions.Count; i++)
        {
            for (int j = i + 1; j < distributions.Count; j++)
            {
                double pairOverlap = 0;
                for (int hour = 0; hour < HourWeekdayGrid.HourBins; hour++)
                    pairOverlap += Math.Min(distributions[i][hour], distributions[j][hour]);

                overlapSum += pairOverlap;
                pairCount++;
            }
        }

        return pairCount == 0 ? 0 : overlapSum / pairCount;
    }

    private static Dictionary<string, int[]> BuildPerUserHourCounts(IReadOnlyCollection<Message> messages)
    {
        var result = new Dictionary<string, int[]>();
        foreach (var message in messages)
        {
            if (!message.IsAuthored)
                continue;

            if (!result.TryGetValue(message.FromId, out var counts))
            {
                counts = new int[HourWeekdayGrid.HourBins];
                result[message.FromId] = counts;
            }

            counts[message.Date.Hour]++;
        }

        return result;
    }

    private static Dictionary<string, double[]> NormalizePerUser(
        IReadOnlyDictionary<string, int[]> perUserHourCounts)
    {
        var result = new Dictionary<string, double[]>(perUserHourCounts.Count);
        foreach (var (user, counts) in perUserHourCounts)
        {
            int total = counts.Sum();
            var normalized = new double[HourWeekdayGrid.HourBins];
            if (total > 0)
            {
                for (int hour = 0; hour < HourWeekdayGrid.HourBins; hour++)
                    normalized[hour] = (double)counts[hour] / total;
            }
            result[user] = normalized;
        }
        return result;
    }

    private static IReadOnlyList<HourlyActivityOverlap> BuildHourlyOverlap(
        IReadOnlyDictionary<string, double[]> perUserNormalized)
    {
        var overlaps = new List<HourlyActivityOverlap>(HourWeekdayGrid.HourBins);
        for (int hour = 0; hour < HourWeekdayGrid.HourBins; hour++)
        {
            double minValue = double.MaxValue;
            foreach (var normalized in perUserNormalized.Values)
                minValue = Math.Min(minValue, normalized[hour]);

            overlaps.Add(new HourlyActivityOverlap
            {
                Hour = hour,
                OverlapScore = minValue,
            });
        }
        return overlaps;
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<int>> BuildTopActiveHours(
        IReadOnlyDictionary<string, int[]> perUserHourCounts)
    {
        var result = new Dictionary<string, IReadOnlyList<int>>(perUserHourCounts.Count);
        foreach (var (user, counts) in perUserHourCounts)
        {
            var topHours = Enumerable.Range(0, HourWeekdayGrid.HourBins)
                .Select(hour => (Hour: hour, Count: counts[hour]))
                .Where(x => x.Count > 0)
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Hour)
                .Take(StatisticsConstants.ActivitySynchrony.TopActiveHoursPerUserCount)
                .Select(x => x.Hour)
                .ToList();

            result[user] = topHours;
        }
        return result;
    }
}
