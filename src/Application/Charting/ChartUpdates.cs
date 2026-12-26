using BlazorECharts.Options;

namespace MultiMessengerAnalytics.Application.Charting;

public static class ChartUpdates
{
    /// <summary>Merged by default, ECharts would keep the series and components the new option dropped.</summary>
    public static SetOptionOptions Replace { get; } = new() { NotMerge = true };
}
