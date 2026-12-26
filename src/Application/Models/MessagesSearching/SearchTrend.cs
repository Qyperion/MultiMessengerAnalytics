using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Application.Models.MessagesSearching;

/// <summary>A search's matches by clock month across the days it ran over — the shown analysis's days, narrowed by the
/// date range of the search — so a month without a match stands as a zero, and the axis shows where the matches stop.</summary>
public sealed class SearchTrend
{
    private readonly CoveredDays _analysis;
    private readonly SearchedDays _searched;

    private SearchTrend(
        IReadOnlyList<SearchTrendMonth> months, IReadOnlyList<SearchTrendSeries> series,
        DateTime firstMatch, DateTime lastMatch, PartialPeriodMarks partialMonths, CoveredDays analysis, SearchedDays searched)
    {
        Months = months;
        Series = series;
        FirstMatch = firstMatch;
        LastMatch = lastMatch;
        PartialMonths = partialMonths;
        _analysis = analysis;
        _searched = searched;
    }

    public IReadOnlyList<SearchTrendMonth> Months { get; }

    public IReadOnlyList<SearchTrendSeries> Series { get; }

    public DateTime FirstMatch { get; }

    public DateTime LastMatch { get; }

    /// <summary>The earliest of the months with the most matches.</summary>
    public SearchTrendMonth BusiestMonth => Months.MaxBy(month => month.Total)!;

    public PartialPeriodMarks PartialMonths { get; }

    /// <summary>A partial month without a match has no bar to hatch.</summary>
    public bool DrawsPartialMonth => Months.Any(month => month.Total > 0 && PartialMonths.NotesByLabel.ContainsKey(month.Label));

    /// <summary>The date range that searches <paramref name="month"/> alone, within the days the search ran over and the
    /// analysis. The analysis ends today while it goes on, so the current month keeps today's matches.</summary>
    public SearchedDays DaysOf(SearchTrendMonth month)
    {
        var first = DateOnly.FromDateTime(Later(month.MonthStart, _analysis.First));
        // The analysis ends on a statistics day, whose last hours are the next calendar day's: a search takes calendar days.
        var last = DateOnly.FromDateTime(Earlier(month.MonthStart.AddMonths(1).AddDays(-1), Later(_analysis.End, LastMatch)));
        return new SearchedDays(
            _searched.First is { } searchedFirst && searchedFirst > first ? searchedFirst : first,
            _searched.Last is { } searchedLast && searchedLast < last ? searchedLast : last);
    }

    /// <param name="members">In the page's participant order; a private chat keeps every one of them as a series.</param>
    /// <param name="analysis">The days of the shown analysis.</param>
    /// <param name="searched">The date range the search ran with.</param>
    public static SearchTrend? Of(
        IReadOnlyList<MessageViewModel> matches, IReadOnlyList<SearchTrendMember> members, bool isGroup, int topK,
        CoveredDays analysis, SearchedDays searched)
    {
        if (matches.Count == 0)
            return null;

        var firstMatch = matches.Min(match => match.Date);
        var lastMatch = matches.Max(match => match.Date);
        var axis = AxisDays(analysis, searched);
        var firstMonth = Earlier(axis.First.StartOfMonth(), firstMatch.StartOfMonth());
        var lastMonth = Later(axis.End.AddDays(-1).StartOfMonth(), lastMatch.StartOfMonth());
        int monthsCount = firstMonth.MonthsUntil(lastMonth) + 1;

        var shown = ShownMembers(matches, members, isGroup, topK);
        var shownIndex = shown.Select((member, index) => (member.Id, index)).ToDictionary(pair => pair.Id, pair => pair.index, StringComparer.Ordinal);
        var foldedIds = new HashSet<string>(StringComparer.Ordinal);
        int othersIndex = shown.Count;

        var counts = new int[monthsCount][];
        for (int i = 0; i < monthsCount; i++)
            counts[i] = new int[shown.Count + 1];

        foreach (var match in matches)
        {
            string fromId = match.Source.FromId ?? string.Empty;
            if (!shownIndex.TryGetValue(fromId, out int seriesIndex))
            {
                seriesIndex = othersIndex;
                foldedIds.Add(fromId);
            }

            counts[firstMonth.MonthsUntil(match.Date.StartOfMonth())][seriesIndex]++;
        }

        List<SearchTrendMonth> months = [.. Enumerable.Range(0, monthsCount).Select(i =>
        {
            var month = firstMonth.AddMonths(i);
            return new SearchTrendMonth(month, PeriodLabel.Month(month), counts[i]);
        })];

        List<SearchTrendSeries> series = [.. shown.Select((member, index) => new SearchTrendSeries(member.Name, index, member.Id))];
        if (foldedIds.Count > 0)
            series.Add(new SearchTrendSeries(GroupPresentationContext.OthersLabel(foldedIds.Count), othersIndex, null));

        return new SearchTrend(months, series, firstMatch, lastMatch, PartialMonthsOf(months, axis), analysis, searched);
    }

    private static CoveredDays AxisDays(CoveredDays analysis, SearchedDays searched)
    {
        var first = searched.First is { } firstDay ? Later(firstDay.ToDateTime(TimeOnly.MinValue), analysis.First) : analysis.First;
        var end = searched.Last is { } lastDay ? Earlier(lastDay.AddDays(1).ToDateTime(TimeOnly.MinValue), analysis.End) : analysis.End;
        // A month the date range cuts short before the analysis ends is not in progress.
        return end < analysis.End ? new CoveredDays(first, end, LastDay: end.AddDays(-1)) : analysis with { First = first };
    }

    private static PartialPeriodMarks PartialMonthsOf(IReadOnlyList<SearchTrendMonth> months, CoveredDays axis)
    {
        var notes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var month in months)
        {
            if (PartialPeriods.Of(month.MonthStart, ActivityChartGrouping.Month, axis) is { } partial)
                notes[month.Label] = PeriodLabel.PartialNote(partial);
        }

        return PartialPeriodMarks.ByLabel(notes);
    }

    private static IReadOnlyList<SearchTrendMember> ShownMembers(
        IReadOnlyList<MessageViewModel> matches, IReadOnlyList<SearchTrendMember> members, bool isGroup, int topK)
    {
        if (!isGroup)
            return members;

        var matchesById = matches
            .GroupBy(match => match.Source.FromId ?? string.Empty, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);

        // OrderByDescending is stable: equal counts keep the page's participant order.
        return GroupPresentationContext.SplitTopK(
            [.. members
                .Where(member => matchesById.GetValueOrDefault(member.Id) > 0)
                .OrderByDescending(member => matchesById[member.Id])],
            topK).Top;
    }

    private static DateTime Earlier(DateTime first, DateTime second) => first <= second ? first : second;

    private static DateTime Later(DateTime first, DateTime second) => first >= second ? first : second;
}

public sealed record SearchTrendMember(string Id, string Name);

/// <param name="MemberId">Null for the series that folds the members past the top into “Others”.</param>
public sealed record SearchTrendSeries(string Name, int Index, string? MemberId);

public sealed record SearchTrendMonth(DateTime MonthStart, string Label, IReadOnlyList<int> Counts)
{
    public int Total => Counts.Sum();
}
