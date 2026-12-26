using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class DayStartFactComponent : ComponentBase
{
    [Parameter, EditorRequired] public DayBoundary Boundary { get; set; }

    public static string TextOf(DayBoundary boundary) => $"Days start at {ThresholdFormat.DayStart(boundary)}";
}
