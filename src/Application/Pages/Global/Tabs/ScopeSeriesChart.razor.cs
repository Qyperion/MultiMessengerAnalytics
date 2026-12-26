using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public sealed record ScopeSeries(string Name, IReadOnlyList<DateViewModel> Cells);

public class ScopeSeriesChartComponent : ComponentBase
{
    /// <summary>The chart draws its series once, so a new key is what redraws it.</summary>
    [Parameter, EditorRequired] public string Key { get; set; } = string.Empty;

    [Parameter, EditorRequired] public IReadOnlyList<ScopeSeries> Series { get; set; } = [];

    [Parameter, EditorRequired] public ApexChartOptions<DateViewModel> Options { get; set; } = new();

    [Parameter, EditorRequired] public int Height { get; set; }
}
