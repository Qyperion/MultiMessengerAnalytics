using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

/// <summary>What a file import holds, as rows of facts: the archives it came from first, the files it did not take
/// last and the provider's other facts between them.</summary>
public class ExportFactsPanelComponent : ComponentBase
{
    [Parameter]
    public ExportFactsTone Tone { get; set; }

    // Framework-set: every panel names what it shows.
    [Parameter, EditorRequired]
    public Icon Icon { get; set; } = default!;

    [Parameter, EditorRequired]
    public string Title { get; set; } = string.Empty;

    [Parameter]
    public FileImportParts? Parts { get; set; }

    [Parameter]
    public IReadOnlyList<FileImportLeftOutLine> LeftOut { get; set; } = [];

    /// <summary>Under the facts, inside the panel.</summary>
    [Parameter]
    public string? Note { get; set; }

    /// <summary>Under the panel.</summary>
    [Parameter]
    public string? Error { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected string ToneClass => Tone switch
    {
        ExportFactsTone.Review => "export-facts export-facts--review",
        _ => "export-facts export-facts--imported",
    };
}

public enum ExportFactsTone
{
    Imported,
    Review,
}
