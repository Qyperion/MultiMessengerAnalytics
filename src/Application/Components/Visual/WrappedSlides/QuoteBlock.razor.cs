using Microsoft.AspNetCore.Components;

namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

public class QuoteBlockComponent : ComponentBase
{
    // Past this many characters the quote takes a smaller size, so a long message still fits its lines.
    private const int LongQuoteChars = 140;

    [Parameter, EditorRequired] public string Text { get; set; } = default!;
    [Parameter, EditorRequired] public string Byline { get; set; } = default!;
    [Parameter, EditorRequired] public string Color { get; set; } = default!;

    protected bool IsLong => Text.Length > LongQuoteChars;

    protected string BorderStyle => $"border-left-color: {Color};";
}
