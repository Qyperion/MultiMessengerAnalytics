using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>The simple view's one strip of a statistics page's tabs. The page keys it, as it keys its full view's
/// strip: AntDesign measures a strip's overflow only when the strip first renders.</summary>
public class StatTabRowStripComponent : ComponentBase
{
    // Every statistics page passes its row, its open pane and what its tabs are drawn from.
    [Parameter, EditorRequired] public IReadOnlyList<StatTabRowItem> Items { get; set; } = default!;

    [Parameter, EditorRequired] public string ActiveKey { get; set; } = default!;

    [Parameter] public EventCallback<string> ActiveKeyChanged { get; set; }

    /// <summary>The parameters of a tab's component: each tab may have its own, as Global's do, or all share one set, as
    /// a chat's and a channel's do.</summary>
    [Parameter, EditorRequired] public Func<StatTabRowItem, IDictionary<string, object>> TabParametersOf { get; set; } = default!;
}
