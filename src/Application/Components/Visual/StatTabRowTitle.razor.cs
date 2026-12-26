using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>A guest's mark is drawn by the strip's own rule in <c>app.css</c>, which finds the tab by this class.</summary>
public class StatTabRowTitleComponent : ComponentBase
{
    // Every strip of the simple view passes its row item.
    [Parameter, EditorRequired] public StatTabRowItem Item { get; set; } = default!;
}
