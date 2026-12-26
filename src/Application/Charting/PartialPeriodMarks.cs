using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

namespace MultiMessengerAnalytics.Application.Charting;

public sealed class PartialPeriodMarks
{
    private PartialPeriodMarks(
        IReadOnlyDictionary<string, string> notesByLabel,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> notesBySeries)
    {
        NotesByLabel = notesByLabel;
        NotesBySeries = notesBySeries;
    }

    /// <summary>What a chart's marks of a partial period mean, under the chart.</summary>
    public const string Legend = "Hatched or dashed: a period that is not complete — the history starts or ends inside it.";

    /// <summary><see cref="Legend"/> under a chart of a search with a date range, which cuts a period short as well.</summary>
    public const string DatedSearchLegend =
        "Hatched or dashed: a period that is not complete — the history or the searched dates start or end inside it.";

    public static PartialPeriodMarks None { get; } = new(new Dictionary<string, string>(), new Dictionary<string, IReadOnlyDictionary<string, string>>());

    public IReadOnlyDictionary<string, string> NotesByLabel { get; }

    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> NotesBySeries { get; }

    public bool IsEmpty => NotesByLabel.Count == 0 && NotesBySeries.Values.All(notes => notes.Count == 0);

    public static PartialPeriodMarks Of(IEnumerable<DateTime> periodStarts, TrendPeriodGrouping grouping, CoveredDays covered) =>
        new(Notes(periodStarts, start => PartialPeriods.Of(start, grouping, covered), start => PeriodLabel.Format(start, grouping)),
            new Dictionary<string, IReadOnlyDictionary<string, string>>());

    public static PartialPeriodMarks Of(IEnumerable<DateTime> periodStarts, ActivityChartGrouping grouping, CoveredDays covered) =>
        new(Notes(periodStarts, start => PartialPeriods.Of(start, grouping, covered), start => PeriodLabel.Format(start, grouping)),
            new Dictionary<string, IReadOnlyDictionary<string, string>>());

    /// <inheritdoc cref="PartialPeriods.Of(DateTime, ActivityChartGrouping, CoveredDays, DateOnly)"/>
    public static PartialPeriodMarks Of(
        IEnumerable<DateTime> periodStarts, ActivityChartGrouping grouping, CoveredDays covered, DateOnly today) =>
        ByLabel(Notes(periodStarts, start => PartialPeriods.Of(start, grouping, covered, today), start => PeriodLabel.Format(start, grouping)));

    public static PartialPeriodMarks ByLabel(IReadOnlyDictionary<string, string> notesByLabel) =>
        new(notesByLabel, new Dictionary<string, IReadOnlyDictionary<string, string>>());

    /// <param name="notesBySeries">Per series name, the notes keyed by axis label.</param>
    public static PartialPeriodMarks PerSeries(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> notesBySeries) =>
        new(new Dictionary<string, string>(), notesBySeries);

    public static IReadOnlyDictionary<string, string> Notes(
        IEnumerable<DateTime> periodStarts, Func<DateTime, PartialPeriod?> partialOf, Func<DateTime, string> label)
    {
        var notes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var start in periodStarts)
            if (partialOf(start) is { } partial)
                notes[label(start)] = PeriodLabel.PartialNote(partial);
        return notes;
    }
}
