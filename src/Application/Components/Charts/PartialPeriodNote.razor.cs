using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>Under a chart that marks its partial periods and has no <see cref="PeriodVolumeStrip"/>, whose note says it.</summary>
public class PartialPeriodNoteComponent : ComponentBase
{
    /// <summary>The marks of the chart above.</summary>
    [Parameter, EditorRequired] public PartialPeriodMarks Marks { get; set; } = PartialPeriodMarks.None;

    /// <summary>What the marks mean, where a period may be cut by more than the history's own ends.</summary>
    [Parameter] public string Legend { get; set; } = PartialPeriodMarks.Legend;
}
