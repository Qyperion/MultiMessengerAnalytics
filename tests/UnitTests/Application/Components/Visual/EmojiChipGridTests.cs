using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Styling;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class EmojiChipGridTests
{
    [Fact]
    public void Glyphs_GrowWithTheCount_AgainstTheMostUsedChip()
    {
        // Act
        var grid = Grid.For([("😂", 40), ("❤", 20), ("👍", 0)]);

        // Assert
        grid.Sizes.Should().Equal(EmojiChip.MaxGlyphPx, EmojiChip.GlyphSizePx(20, 40), EmojiChip.MinGlyphPx);
    }

    [Fact]
    public void NoItems_LeaveNoChips()
    {
        // Act
        var grid = Grid.For([]);

        // Assert
        grid.Sizes.Should().BeEmpty();
    }

    private sealed class Grid : EmojiChipGridComponent
    {
        public static Grid For(IEnumerable<(string Glyph, int Count)> items)
        {
            var grid = new Grid { Items = items, EmptyText = "No emoji." };
            grid.OnParametersSet();
            return grid;
        }

        public IReadOnlyList<int> Sizes => [.. Chips.Select(chip => GlyphSizePx(chip.Count))];
    }
}
