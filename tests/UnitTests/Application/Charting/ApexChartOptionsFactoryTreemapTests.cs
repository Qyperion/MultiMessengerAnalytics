using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;

using Xunit;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class ApexChartOptionsFactoryTreemapTests
{
    // White on the lightest shades had a contrast of 1.5 : 1.
    [Fact]
    public void TileLabels_AreDark_OnTheTilesOfTheApp()
    {
        // Act
        var options = CreateTreemapOptions<TreemapTile>(TreemapPalette.Tile);

        // Assert
        options.DataLabels.Style.Colors.Should().Equal(BarLabel.Dark);
        BarLabel.ColorOn(TreemapPalette.Rest).Should().Be(BarLabel.Dark, "the tile of the rest carries the same labels");
    }
}
