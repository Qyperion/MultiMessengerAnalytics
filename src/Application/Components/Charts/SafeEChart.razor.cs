using BlazorECharts;
using BlazorECharts.Options;
using BlazorECharts.Runtime;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;

using Serilog;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>An <see cref="EChart"/> that names its owner: a chart the browser could not draw is logged with the
/// component that drew it and leaves a sentence in its place, and the button that saves the chart as a picture names
/// the file after the owner. Every ECharts chart of the app goes through it.</summary>
public class SafeEChartComponent : ComponentBase
{
    /// <summary>The component that draws the chart, named in the log.</summary>
    [Parameter, EditorRequired] public IComponent Owner { get; set; } = default!;

    [Parameter] public ChartOptions? Options { get; set; }
    [Parameter] public SetOptionOptions UpdateOptions { get; set; } = new();
    [Parameter] public string? Height { get; set; }
    [Parameter] public string? Class { get; set; }
    [Parameter] public EventCallback<EChartInstance> OnReady { get; set; }

    /// <summary>What belongs to the chart, such as an <see cref="EChartEvent{TEvent}"/>.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Shown in the chart's place while it has no options; without it the chart is drawn empty.</summary>
    [Parameter] public string? EmptyText { get; set; }

    /// <summary>Of the saved picture, without the extension; the owner's name in words by default.</summary>
    [Parameter] public string? FileName { get; set; }

    public EChartInstance? Instance => Chart?.Instance;

    protected EChart? Chart { get; set; }

    /// <summary>Kept between renders: a new object would apply to the chart as new options do.</summary>
    protected ChartOptions Defaults { get; private set; } = new();

    // A new option gets a fresh chart: the one that failed may have been only this option's fault.
    protected int Generation { get; private set; }

    private string? _defaultsFileName;
    private ChartOptions? _appliedOptions;

    protected override void OnParametersSet()
    {
        string fileName = FileName ?? EChartSaving.FileNameOf(Owner);
        if (fileName != _defaultsFileName)
        {
            _defaultsFileName = fileName;
            Defaults = EChartSaving.Defaults(fileName);
        }

        if (!ReferenceEquals(_appliedOptions, Options))
        {
            if (Chart is { State: ChartState.Failed })
                Generation++;
            _appliedOptions = Options;
        }
    }

    protected void OnChartError(EChartsError error) =>
        Log.Warning(
            error.Exception,
            "{Owner} could not draw its chart ({Code} during {Operation}): {Message}",
            Owner.GetType().Name, error.Code, error.Operation, error.Message);
}
