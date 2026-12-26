using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using System.Globalization;
using System.Net;
using System.Text.Json;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class ChatLifespansCardComponent : ComponentBase
{
    // The Chats tab always passes the view of its own result.
    [Parameter, EditorRequired] public GlobalChatsView View { get; set; } = default!;

    [Parameter, EditorRequired] public DayBoundary DayBoundary { get; set; } = DayBoundary.Default;

    public sealed record LifespanSeriesModel(string Name, string Color, IReadOnlyList<ChatLifespanPoint> Points);

    public enum LifespanView
    {
        Lifelines,
        Strips,
        Scatter,
    }

    protected LifespanView ShownLifespanView { get; set; } = LifespanView.Lifelines;

    protected bool ShowsEveryLifeline { get; set; }

    private readonly MemoCache _derivedValues = new();
    private GlobalChatsView? _derivedFrom;
    private DayBoundary _derivedWith;
    private int _derivedValuesVersion;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_derivedFrom, View) && _derivedWith == DayBoundary)
            return;

        _derivedFrom = View;
        _derivedWith = DayBoundary;
        _derivedValues.Clear();
        _derivedValuesVersion++;
    }

    /// <summary>Blazor-ApexCharts draws a series only on creation, and a scope switch reuses the card, so the key
    /// changes with every new view.</summary>
    protected string ScatterKey => string.Create(CultureInfo.InvariantCulture, $"lifespans-{_derivedValuesVersion}");

    protected bool HasLifespan => View.LifespanPoints.Count > 0;

    protected ChatLifelines Lifelines => _derivedValues.GetOrCompute($"{nameof(Lifelines)}:{ShowsEveryLifeline}", () => ChatLifelines.Of(
        View.LifespanPoints, DayBoundary, ShowsEveryLifeline ? null : ChatLifelines.BusiestShown));

    protected TimelineRows LifelineRows =>
        _derivedValues.GetOrCompute($"{nameof(LifelineRows)}:{ShowsEveryLifeline}", () => TimelineRows.Of(Lifelines));

    protected bool HasMoreLifelines => View.LifespanPoints.Count > ChatLifelines.BusiestShown;

    protected ActivityStrips ActivityStrips => _derivedValues.GetOrCompute($"{nameof(ActivityStrips)}:{ShowsEveryLifeline}", () =>
        View.ActivityStrips(DayBoundary, ShowsEveryLifeline ? null : ChatLifelines.BusiestShown));

    protected string LifespanNote => ShownLifespanView switch
    {
        LifespanView.Scatter =>
            "Each point is a chat: where it started (x) and last spoke (y), colored by how recently it was active.",
        LifespanView.Strips =>
            $"A row per chat, the oldest chat on top, and a cell per {StripPeriodNoun}: the darker the cell, the more messages "
            + $"the chat had in it; a blank one is a {StripPeriodNoun} without a message. The color steps are shared by all "
            + "rows and listed under the chart." + BusiestShownNote,
        _ => "A bar per chat from its first message to its last, the oldest chat on top, colored by how recently it was active."
            + BusiestShownNote,
    };

    private string BusiestShownNote =>
        Lifelines.LeavesChatsOut ? $" Shown: the {NumberFormat.Integer(Lifelines.Lines.Count)} busiest chats." : string.Empty;

    private string StripPeriodNoun => ActivityStrips.Grouping == ActivityChartGrouping.Quarter ? "quarter" : "month";

    protected const string TooFewPeriodsForStripsText =
        "The strips compare a chat's periods, and there are fewer than three here. Lifelines and Scatter show this stretch.";

    protected IReadOnlyList<LifespanSeriesModel> LifespanSeries => _derivedValues.GetOrCompute(nameof(LifespanSeries), () =>
        (IReadOnlyList<LifespanSeriesModel>)new[] { RecencyClass.Active, RecencyClass.Fading, RecencyClass.Dormant }
            .Select(recency => new LifespanSeriesModel(
                RecencyStyle.Label(recency),
                RecencyStyle.ChartColor(recency),
                View.LifespanPoints.Where(point => point.Recency == recency).ToList()))
            .Where(series => series.Points.Count > 0)
            .ToList());

    protected ApexChartOptions<ChatLifespanPoint> LifespanOptions => _derivedValues.GetOrCompute(nameof(LifespanOptions), () =>
    {
        var options = CreateChartOptions<ChatLifespanPoint>(
            colors: LifespanSeries.Select(series => series.Color).ToList(),
            yAxisTitle: "Last message",
            xAxisTitle: "First message");
        // Both axes are dates; the y value is carried as epoch milliseconds so the numeric axis can plot it.
        UseDateTimeAxis(options, View.LifespanPoints.Count);
        UseYearDateTimeRange(
            options,
            View.LifespanPoints.Min(point => point.FirstMessageDate),
            View.LifespanPoints.Max(point => point.FirstMessageDate));
        UseYearValueAxis(
            options,
            View.LifespanPoints.Min(point => point.LastMessageDate),
            View.LifespanPoints.Max(point => point.LastMessageDate));
        options.Markers = new Markers { Size = 6 };
        options.Tooltip.Custom = LifespanTooltipJs(LifespanSeries, DayBoundary);
        return options;
    });

    /// <summary>ApexCharts knows a point only by its two dates, so the chat's name travels in the tooltip.</summary>
    private static string LifespanTooltipJs(IReadOnlyList<LifespanSeriesModel> series, DayBoundary dayBoundary)
    {
        var rows = series.Select(recency => recency.Points.Select(point => new[]
        {
            WebUtility.HtmlEncode(point.Name),
            WebUtility.HtmlEncode($"{recency.Name}: {PeriodLabel.DayRange(point.FirstMessageDate, point.LastMessageDate, dayBoundary)}"),
        }));
        return $$"""
            function (opts) {
                var rows = {{JsonSerializer.Serialize(rows)}};
                var row = (rows[opts.seriesIndex] || [])[opts.dataPointIndex];
                return row ? apexTooltip.card(row[0], [row[1]], opts.w.globals.colors[opts.seriesIndex]) : '';
            }
            """;
    }
}
