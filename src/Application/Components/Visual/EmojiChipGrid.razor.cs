using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class EmojiChipGridComponent : ComponentBase
{
    /// <summary>Most used first.</summary>
    [Parameter, EditorRequired] public IEnumerable<(string Glyph, int Count)> Items { get; set; } = [];

    [Parameter, EditorRequired] public string EmptyText { get; set; } = string.Empty;

    protected IReadOnlyList<(string Glyph, int Count)> Chips { get; private set; } = [];

    private int _maxCount;

    protected override void OnParametersSet()
    {
        Chips = [.. Items];
        _maxCount = Chips.Count > 0 ? Chips.Max(chip => chip.Count) : 0;
    }

    protected int GlyphSizePx(int count) => EmojiChip.GlyphSizePx(count, _maxCount);

    protected string GlyphSize(int count) => CssPx.Of(GlyphSizePx(count));
}
