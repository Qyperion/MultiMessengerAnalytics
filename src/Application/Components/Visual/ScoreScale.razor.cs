using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class ScoreScaleComponent : ComponentBase
{
    /// <summary>0..100; null where there is nothing to score.</summary>
    [Parameter, EditorRequired] public double? ValuePercent { get; set; }

    [Parameter] public string Label { get; set; } = "";

    protected string Value => ValuePercent is { } percent ? NumberFormat.PercentValue(percent) : Placeholder.Missing;

    protected string Title => $"{Label}: {Value}";

    protected string FillStyle =>
        $"width:{Math.Clamp(ValuePercent ?? 0, 0, 100).ToString("0.##", CultureInfo.InvariantCulture)}%;";
}
