using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>The full view's strip of a statistics page's tabs, a group's sub-tabs in a strip of their own. The page keys it,
/// as it keys the simple view's <see cref="StatTabRowStrip"/>.</summary>
public class StatTabTreeStripComponent : ComponentBase
{
    // Every statistics page passes its tabs, its open tab and what its tabs are drawn from.
    [Parameter, EditorRequired] public IReadOnlyList<StatTabDefinition> Items { get; set; } = default!;

    [Parameter, EditorRequired] public string ActiveKey { get; set; } = default!;

    [Parameter] public EventCallback<string> ActiveKeyChanged { get; set; }

    [Parameter, EditorRequired] public Func<StatTabDefinition, IDictionary<string, object>> TabParametersOf { get; set; } = default!;

    [Parameter] public Func<StatTabDefinition, string> TitleOf { get; set; } = tab => tab.Title;

    /// <summary>The open sub-tab of a group; asked only by a page whose tabs have sub-tabs, as the callback below.</summary>
    [Parameter] public Func<StatTabDefinition, string?> ActiveSubTabKeyOf { get; set; } = _ => null;

    [Parameter] public Func<StatTabDefinition, EventCallback<string>> SubTabChangedOf { get; set; } = _ => default;
}
