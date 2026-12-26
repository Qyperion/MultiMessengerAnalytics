using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using System.Globalization;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

public class SearchTrendCardComponent : ComponentBase
{
    private const int MonthsInYear = 12;
    private const int ApexDefaultColumnWidthPercent = 70;

    [Parameter, EditorRequired] public IReadOnlyList<MessageViewModel> Matches { get; set; } = [];

    [Parameter] public SearchedDays Searched { get; set; }

    [Parameter, EditorRequired] public CoveredDays Covered { get; set; }

    /// <summary>In the page's participant order; a private chat keeps every one of them as a series.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<SearchTrendMember> Members { get; set; } = [];

    [Parameter] public bool IsGroup { get; set; }

    [Parameter] public int TopK { get; set; } = GroupPresentationContext.DefaultTopK;

    [Parameter, EditorRequired] public IReadOnlyDictionary<string, string> ColorMap { get; set; } = new Dictionary<string, string>();

    [Parameter] public EventCallback<SearchedDays> OnMonthClicked { get; set; }

    private IReadOnlyList<MessageViewModel>? _computedFor;
    private CoveredDays _coveredFor;

    protected int ChartKey { get; private set; }

    protected SearchTrend? Trend { get; private set; }

    protected ApexChartOptions<SearchTrendMonth> ChartOptions { get; private set; } = new();

    protected string SummaryLine { get; private set; } = string.Empty;

    protected string PartialMonthsLegend =>
        Searched is { First: null, Last: null } ? PartialPeriodMarks.Legend : PartialPeriodMarks.DatedSearchLegend;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_computedFor, Matches) && _coveredFor == Covered)
            return;

        _computedFor = Matches;
        _coveredFor = Covered;
        ChartKey++;
        Compute();
    }

    protected Task OnBarClicked(SelectedData<SearchTrendMonth> selected) =>
        Trend is { } trend && selected.DataPointIndex >= 0 && selected.DataPointIndex < trend.Months.Count
            ? OnMonthClicked.InvokeAsync(trend.DaysOf(trend.Months[selected.DataPointIndex]))
            : Task.CompletedTask;

    private void Compute()
    {
        Trend = SearchTrend.Of(Matches, Members, IsGroup, TopK, Covered, Searched);
        if (Trend is not { } trend)
        {
            SummaryLine = string.Empty;
            return;
        }

        ChartOptions = CreateChartOptions<SearchTrendMonth>(
            UserColorsPalette.ShownMemberColors(ColorMap, [.. trend.Series.Select(series => series.MemberId)]).ToList(),
            yAxisTitle: "Matches", xAxisTitle: "Month", stacked: true);
        UseSparsePeriodLabels(ChartOptions, trend.Months.Count, ActivityChartGrouping.Month);
        UseWholeNumberValueAxis(ChartOptions, trend.Months.Select(month => (double)month.Total));
        MarkPartialPeriods(ChartOptions, trend.PartialMonths);
        if (trend.Months.Count < MonthsInYear)
            ChartOptions.PlotOptions = new PlotOptions { Bar = new PlotOptionsBar { ColumnWidth = ShortAxisColumnWidth(trend.Months.Count) } };

        // The first and the last match are dated as the table below dates every message and the search filters them: on
        // the clock, not by the statistics day.
        var busiest = trend.BusiestMonth;
        SummaryLine =
            $"First: {DateFormat.Day(trend.FirstMatch)} · Last: {DateFormat.Day(trend.LastMatch)} · " +
            $"Busiest month: {PeriodLabel.Month(busiest.MonthStart)} ({NumberFormat.Integer(busiest.Total)}). Click a month to see its matches.";
    }

    /// <summary>A month on an axis shorter than a year keeps the width it has on a year's, so the one month a click leaves
    /// does not fill the plot.</summary>
    private static string ShortAxisColumnWidth(int months) =>
        $"{(ApexDefaultColumnWidthPercent * months / MonthsInYear).ToString(CultureInfo.InvariantCulture)}%";
}
