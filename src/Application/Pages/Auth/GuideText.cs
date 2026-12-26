using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace MultiMessengerAnalytics.Application.Pages.Auth;

/// <summary>A sentence of a provider's file guide, the words between two pairs of asterisks in bold. Built in code: in
/// markup the line breaks between the pieces would come out as spaces before a comma.</summary>
public sealed class GuideText : ComponentBase
{
    private const string BoldMark = "**";

    [Parameter, EditorRequired]
    public string Text { get; set; } = string.Empty;

    public static IEnumerable<(string Text, bool IsBold)> PartsOf(string text) => text
        .Split(BoldMark)
        .Select((part, index) => (Text: part, IsBold: index % 2 == 1))
        .Where(part => part.Text.Length > 0);

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        foreach (var (text, isBold) in PartsOf(Text))
        {
            if (!isBold)
            {
                builder.AddContent(0, text);
                continue;
            }

            builder.OpenElement(1, "b");
            builder.AddContent(2, text);
            builder.CloseElement();
        }
    }
}
