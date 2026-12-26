using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

/// <summary>A deck as a page of its own, with no app behind it. Nothing cascades <see cref="WrappedDeckLinks"/> to its
/// slides, so they come without the links into the app.</summary>
public class WrappedDeckDocumentComponent : ComponentBase
{
    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    [Parameter, EditorRequired] public WrappedYearData Data { get; set; } = default!;

    [Parameter, EditorRequired] public IReadOnlyList<WrappedSlideData> Slides { get; set; } = default!;

    /// <summary>The text of the style sheets, in the order they apply.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<string> Styles { get; set; } = default!;

    /// <summary>The text of the scripts, in the order they run.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<string> Scripts { get; set; } = default!;

    // Spelled out, so a printed slide or a picture of it still says where the app is.
    protected static string RepositoryName { get; } = ExternalSites.GitHub[(Uri.UriSchemeHttps + Uri.SchemeDelimiter).Length..];
}
