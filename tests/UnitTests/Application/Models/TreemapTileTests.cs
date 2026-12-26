using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class TreemapTileTests
{
    [Fact]
    public void TopWithRest_FoldsTheTailIntoOneTile_NamedAsTheTablesOthersRow()
    {
        // Arrange
        (string Name, int Count)[] ranked = [("a", 9), ("b", 5), ("c", 3), ("d", 2), ("e", 1)];

        // Act
        var tiles = TreemapTile.TopWithRest(ranked, 3, item => item.Name, item => item.Count);

        // Assert
        tiles.Should().Equal(
            new TreemapTile("a", 9), new TreemapTile("b", 5), new TreemapTile("c", 3), new TreemapTile("Others (2)", 3, IsRest: true));
    }

    [Fact]
    public void TopWithRest_AddsNoRest_WhenEverythingFits()
    {
        // Arrange
        (string Name, int Count)[] ranked = [("a", 9), ("b", 5)];

        // Act
        var tiles = TreemapTile.TopWithRest(ranked, 3, item => item.Name, item => item.Count);

        // Assert
        tiles.Should().OnlyContain(tile => !tile.IsRest).And.HaveCount(2);
    }

    [Fact]
    public void Top_LeavesTheTailOut()
    {
        // Arrange
        (string Name, int Count)[] ranked = [("a", 9), ("b", 5), ("c", 3), ("d", 2), ("e", 1)];

        // Act
        var tiles = TreemapTile.Top(ranked, 3, item => item.Name, item => item.Count);

        // Assert
        tiles.Should().Equal(new TreemapTile("a", 9), new TreemapTile("b", 5), new TreemapTile("c", 3));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void TreemapChart_DrawsFromThreeTiles(int count, bool draws)
    {
        // Arrange
        var tiles = Enumerable.Range(1, count).Select(index => new TreemapTile($"t{index}", index)).ToList();

        // Act
        var chart = new TreemapProbe(tiles);

        // Assert
        chart.Drawn.Should().Be(draws);
    }

    private sealed class TreemapProbe : TreemapChartComponent
    {
        public TreemapProbe(IReadOnlyList<TreemapTile> tiles) => Tiles = tiles;

        public bool Drawn => Draws;
    }
}
