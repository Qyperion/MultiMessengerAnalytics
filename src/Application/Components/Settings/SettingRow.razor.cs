using Microsoft.AspNetCore.Components;

using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Components.Settings;

public class SettingRowComponent : ComponentBase
{
    [Parameter, EditorRequired] public Icon Icon { get; set; } = default!;

    [Parameter, EditorRequired] public string Title { get; set; } = string.Empty;

    [Parameter] public bool Danger { get; set; }

    [Parameter] public RenderFragment? TitleTag { get; set; }

    [Parameter] public RenderFragment? Control { get; set; }

    /// <summary>For a switch, which is read together with its title: it follows the title instead of standing at the
    /// row's right edge, where the selects and numbers line up.</summary>
    [Parameter] public bool ControlAfterTitle { get; set; }

    /// <summary>For a row without a <see cref="Control"/> beside one that has a select or a button: their titles then
    /// stay level.</summary>
    [Parameter] public bool HeadOfControlHeight { get; set; }

    [Parameter] public RenderFragment? Description { get; set; }

    [Parameter] public RenderFragment? Example { get; set; }

    /// <summary>Null for a box that shows a fact rather than an example.</summary>
    [Parameter] public string? ExampleCaption { get; set; } = "Example";

    [Parameter] public RenderFragment? Details { get; set; }
}
