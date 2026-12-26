using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

/// <summary>A row of <see cref="ExportFactsPanelComponent"/>; nothing when there is no value.</summary>
public class ExportFactComponent : ComponentBase
{
    // Framework-set: every row names its fact.
    [Parameter, EditorRequired]
    public string Term { get; set; } = default!;

    [Parameter]
    public string? Value { get; set; }

    /// <summary>Why the value is what it is, under it.</summary>
    [Parameter]
    public string? Why { get; set; }
}
