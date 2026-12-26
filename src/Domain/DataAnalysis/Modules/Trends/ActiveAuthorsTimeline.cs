using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

/// <summary>Empty periods are kept with zero authors so gaps read as gaps.</summary>
public sealed class ActiveAuthorsTimeline
{
    /// <summary>Always carries all groupings (empty lists when there is no authored message).</summary>
    public IReadOnlyDictionary<ActivityChartGrouping, IReadOnlyList<ActiveAuthorsPoint>> PointsByGrouping { get; }

    /// <summary>A grouping is absent when there is no authored message. The daily peak is also the Highlights'
    /// liveliest day.</summary>
    public IReadOnlyDictionary<ActivityChartGrouping, ActiveAuthorsPoint> PeaksByGrouping { get; }

    public ActiveAuthorsTimeline(IReadOnlyCollection<Message> messages, DayBoundary dayBoundary)
    {
        ArgumentNullException.ThrowIfNull(messages);

        var authored = messages.Where(message => message.IsAuthored).ToList();

        var points = new Dictionary<ActivityChartGrouping, IReadOnlyList<ActiveAuthorsPoint>>();
        var peaks = new Dictionary<ActivityChartGrouping, ActiveAuthorsPoint>();

        if (authored.Count == 0)
        {
            foreach (var grouping in Enum.GetValues<ActivityChartGrouping>())
                points[grouping] = [];
            PointsByGrouping = points;
            PeaksByGrouping = peaks;
            return;
        }

        var first = authored.Min(message => message.Date);
        var last = authored.Max(message => message.Date);

        foreach (var grouping in Enum.GetValues<ActivityChartGrouping>())
        {
            var series = BuildSeries(authored, first, last, grouping, dayBoundary);
            points[grouping] = series;
            if (PeakOf(series) is { } peak)
                peaks[grouping] = peak;
        }

        PointsByGrouping = points;
        PeaksByGrouping = peaks;
    }

    private static IReadOnlyList<ActiveAuthorsPoint> BuildSeries(
        IReadOnlyList<Message> authored, DateTime first, DateTime last, ActivityChartGrouping grouping,
        DayBoundary dayBoundary)
    {
        var period = ActivityPeriods.ToPeriod(grouping);
        return PeriodBucketer.Aggregate(
            first, last, period, authored,
            message => message.Date,
            () => new AuthorsAccumulator(),
            (accumulator, message) => accumulator.Add(message.FromId),
            (accumulator, start) => accumulator.ToPoint(start),
            dayBoundary);
    }

    /// <summary>Of a tie, the period with more messages, then the earlier; null when no one wrote.</summary>
    public static ActiveAuthorsPoint? PeakOf(IReadOnlyList<ActiveAuthorsPoint> points) =>
        points
            .Where(point => point.DistinctAuthors > 0)
            .OrderByDescending(point => point.DistinctAuthors)
            .ThenByDescending(point => point.MessagesCount)
            .ThenBy(point => point.PeriodStart)
            .FirstOrDefault();

    private sealed class AuthorsAccumulator
    {
        private readonly HashSet<string> _authors = new(StringComparer.Ordinal);
        private int _messages;

        public void Add(string fromId)
        {
            _messages++;
            _authors.Add(fromId);
        }

        public ActiveAuthorsPoint ToPoint(DateTime periodStart) => new()
        {
            PeriodStart = periodStart,
            DistinctAuthors = _authors.Count,
            MessagesCount = _messages,
        };
    }
}
