using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>Edits <see cref="Settings"/> in place and raises <see cref="Changed"/> for the host to redraw.</summary>
public class WordCloudToolbarComponent : ComponentBase
{
    protected static IReadOnlyDictionary<string, object> WordCountAttributes { get; } =
        new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["min"] = "50",
            ["max"] = "1000",
            ["step"] = "50",
        };

    [Parameter, EditorRequired] public WordCloudSettings Settings { get; set; } = default!;

    [Parameter] public EventCallback Changed { get; set; }

    [Parameter] public bool ShowMinWordLength { get; set; } = true;

    protected Task NotifyChanged() => Changed.InvokeAsync();
}
