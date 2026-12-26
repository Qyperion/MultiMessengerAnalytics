using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>The chart above must use <see cref="ApexChartOptionsFactory.FadeLowVolumePeriods{TViewModel}"/> and
/// <see cref="ApexChartOptionsFactory.AlignWithVolumeStrip{TViewModel}"/> to line up with this strip.</summary>
public class PeriodVolumeStripComponent : ComponentBase
{
    protected const int StripHeightPx = 96;

    protected const int LowVolumeThreshold = StatisticsDisplayConstants.Trends.LowVolumeMessagesThreshold;

    /// <summary>The same periods, in the same order, as the chart above.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<PeriodVolume> Periods { get; set; } = [];

    [Parameter, EditorRequired] public ActivityChartGrouping Granularity { get; set; }

    [Parameter] public PartialPeriodMarks PartialPeriods { get; set; } = PartialPeriodMarks.None;

    /// <summary>The <see cref="ApexChartOptionsFactory.ShareCursor{TViewModel}"/> group of the chart above.</summary>
    [Parameter] public string? CursorGroup { get; set; }

    private PartialPeriodMarks _markedPeriods = PartialPeriodMarks.None;

    protected ApexChartOptions<PeriodVolume> Options { get; private set; } = CreateVolumeStripOptions();

    /// <summary>Blazor-ApexCharts draws a series once, so another period axis needs another chart.</summary>
    protected string AxisKey { get; private set; } = string.Empty;

    protected bool HasLowVolumePeriods => LowVolumeRuns(Periods, LowVolumeThreshold).Count > 0;

    protected string? Note
    {
        get
        {
            string?[] sentences =
            [
                HasLowVolumePeriods
                    ? $"Faded: periods with fewer than {NumberFormat.Integer(LowVolumeThreshold)} messages — a share or an average there rests on a handful of messages."
                    : null,
                PartialPeriods.IsEmpty ? null : PartialPeriodMarks.Legend,
            ];
            return string.Join(' ', sentences.OfType<string>()) is { Length: > 0 } note ? note : null;
        }
    }

    protected override void OnParametersSet()
    {
        string axisKey = Periods.Count == 0
            ? string.Empty
            : $"{Granularity}:{Periods.Count}:{Periods[0].Label}:{Periods[^1].Label}";
        if (axisKey == AxisKey && ReferenceEquals(PartialPeriods, _markedPeriods))
            return;

        AxisKey = axisKey;
        _markedPeriods = PartialPeriods;
        Options = CreateVolumeStripOptions();
        UseSparsePeriodLabels(Options, Periods.Count, Granularity);
        MarkPartialPeriods(Options, PartialPeriods);
        if (CursorGroup is { } group)
            ShareCursor(Options, group);
    }
}
