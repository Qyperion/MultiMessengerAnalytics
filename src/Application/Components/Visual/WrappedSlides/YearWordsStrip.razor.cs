using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Wrapped;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class YearWordsStripComponent : ComponentBase
{
    /// <summary>Oldest first.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<WrappedYearWord> Words { get; set; } = default!;

    [Parameter, EditorRequired] public int Year { get; set; }

    protected static string OrderStyle(int index) => WrappedCss.Stagger(2, index);
}
