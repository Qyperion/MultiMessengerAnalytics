using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;

/// <summary>A year without messages between the first and the last is a row of zeros, not a gap.</summary>
public sealed class YearOverYearStatistics
{
    public IReadOnlyList<YearOverYearMonthlyData> ByYear { get; } = [];
    public IReadOnlyList<YearOverYearDelta> AnnualDeltas { get; } = [];

    public YearOverYearStatistics(IReadOnlyCollection<Message> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);

        if (messages.IsEmpty())
            return;

        ByYear = BuildByYear(messages);
        AnnualDeltas = BuildAnnualDeltas(ByYear);
    }

    private static IReadOnlyList<YearOverYearMonthlyData> BuildByYear(IReadOnlyCollection<Message> messages)
    {
        int firstYear = messages.Min(m => m.Date.Year);
        int lastYear = messages.Max(m => m.Date.Year);
        var monthlyByYear = new int[lastYear - firstYear + 1][];
        for (int i = 0; i < monthlyByYear.Length; i++)
            monthlyByYear[i] = new int[12];

        foreach (var message in messages)
            monthlyByYear[message.Date.Year - firstYear][message.Date.Month - 1]++;

        return monthlyByYear
            .Select((monthly, index) => new YearOverYearMonthlyData
            {
                Year = firstYear + index,
                MessagesByMonth = monthly,
                TotalForYear = monthly.Sum(),
            })
            .ToList();
    }

    private static IReadOnlyList<YearOverYearDelta> BuildAnnualDeltas(IReadOnlyList<YearOverYearMonthlyData> byYear)
    {
        if (byYear.Count < 2)
            return [];

        var deltas = new List<YearOverYearDelta>(byYear.Count - 1);
        for (int i = 1; i < byYear.Count; i++)
        {
            var previous = byYear[i - 1];
            var current = byYear[i];

            int diff = current.TotalForYear - previous.TotalForYear;
            double? percent = previous.TotalForYear > 0
                ? PercentageShares.Of(diff, previous.TotalForYear)
                : null;

            deltas.Add(new YearOverYearDelta
            {
                FromYear = previous.Year,
                ToYear = current.Year,
                Difference = diff,
                PercentageChange = percent,
            });
        }
        return deltas;
    }
}
