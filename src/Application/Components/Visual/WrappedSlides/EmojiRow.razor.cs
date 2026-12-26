using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Wrapped;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class EmojiRowComponent : ComponentBase
{
    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    /// <summary>Most used first.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<ReactionSummary> Reactions { get; set; } = default!;

    protected static string ItemStyle(int index) => WrappedCss.Stagger(3, index);
}
