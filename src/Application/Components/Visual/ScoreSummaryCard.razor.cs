using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class ScoreSummaryCardComponent : ComponentBase
{
    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    [Parameter] public string? TitleHint { get; set; }

    /// <summary>0..100; null where there is nothing to score.</summary>
    [Parameter, EditorRequired] public double? ValuePercent { get; set; }

    [Parameter] public string ScaleLabel { get; set; } = "";

    [Parameter] public RenderFragment? Note { get; set; }

    [Parameter] public IReadOnlyList<HeadlineFigure> Figures { get; set; } = [];
}
