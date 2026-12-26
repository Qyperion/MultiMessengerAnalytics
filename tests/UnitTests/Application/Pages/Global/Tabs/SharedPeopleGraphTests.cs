using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;

using System.Text.Json;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global.Tabs;

public class SharedPeopleGraphTests
{
    private const double FrameHeightPx = SharedPeopleGraphComponent.FrameHeightPx;
    private const double LayoutScale = 1000;
    private const double LabelDistancePx = 5;

    // Two groups of the very same people, which the force layout alone puts on one spot.
    private static readonly SharedGraphNode[] Nodes =
    [
        new("g:1", "Garden Club! Garden Club! Garden!!", true, 5, "1"),
        new("g:2", "OPEN SOURCE", true, 5, "2"),
        .. Enumerable.Range(1, 5).Select(index => new SharedGraphNode($"p:{index}", $"Person {index}", false, 2, null)),
    ];

    private static readonly SharedGraphLink[] Links =
        [.. Nodes.Where(node => !node.IsGroup).SelectMany(person => new SharedGraphLink[] { new(person.Id, "g:1"), new(person.Id, "g:2") })];

    [Fact]
    public void Build_KeepsTwoGroupsOfTheSamePeopleApart_TheirNamesIncluded()
    {
        // Act
        var data = Write(SharedPeopleGraphComponent.Build(Nodes, Links)).GetProperty("series").GetProperty("data");

        // Assert
        var (first, second) = (BoxOf(data[0]), BoxOf(data[1]));
        bool apartAcross = first.Right <= second.Left || second.Right <= first.Left;
        bool apartDown = first.Bottom <= second.Top || second.Bottom <= first.Top;
        (apartAcross || apartDown).Should().BeTrue();
    }

    [Fact]
    public void Build_FitsTheWholeNetworkBetweenTheSides_KeepingItsShapeOnAnyWidth()
    {
        // Act
        var series = Write(SharedPeopleGraphComponent.Build(Nodes, Links)).GetProperty("series");

        // Assert
        series.GetProperty("preserveAspect").GetString().Should().Be("contain");
        DrawnUnitPx(series).Should().BeApproximately(FrameHeightPx / LayoutScale, 1e-9);
    }

    [Fact]
    public void Build_OfOnePersonInTwoGroups_DrawsTheRowAtTheSameScale()
    {
        // Arrange
        SharedGraphNode[] nodes = [new("p:1", "Person 1", false, 2, null), new("g:1", "Garden Club", true, 1, "1"), new("g:2", "OPEN SOURCE", true, 1, "2")];

        // Act
        var series = Write(SharedPeopleGraphComponent.Build(nodes, [new("p:1", "g:1"), new("p:1", "g:2")])).GetProperty("series");

        // Assert
        series.GetProperty("data").EnumerateArray().Select(node => node.GetProperty("y").GetDouble()).Distinct().Should().ContainSingle();
        series.GetProperty("preserveAspect").GetString().Should().Be("contain");
        DrawnUnitPx(series).Should().BeApproximately(FrameHeightPx / LayoutScale, 1e-9);
    }

    // The pixels a unit of the nodes' coordinates takes on a chart wide enough: ECharts makes a flat box two units tall.
    private static double DrawnUnitPx(JsonElement series)
    {
        var y = series.GetProperty("data").EnumerateArray().Select(node => node.GetProperty("y").GetDouble()).ToList();
        double heightUnits = y.Max() - y.Min();
        double heightPx = SharedPeopleGraphComponent.ChartHeightPx - series.GetProperty("top").GetDouble() - series.GetProperty("bottom").GetDouble();
        return heightPx / (heightUnits > 0 ? heightUnits : 2);
    }

    [Fact]
    public void Build_DrawsTheSamePictureEveryTime()
    {
        // Act
        string first = Write(SharedPeopleGraphComponent.Build(Nodes, Links)).GetRawText();
        string second = Write(SharedPeopleGraphComponent.Build(Nodes, Links)).GetRawText();

        // Assert
        second.Should().Be(first);
    }

    [Theory]
    [InlineData("Сад", 8.5 + 2 * 7)]
    [InlineData("OPEN SOURCE", 10 * 8.5 + 3.5)]
    [InlineData("Дачники, ДР😎", 8.5 + 7 * 7 + 3.5 + 2 * 8.5 + 14)]
    public void LabelWidthPx_GivesCapitalsSpacesAndEmojiTheirOwnWidths(string text, double expected)
    {
        // Act
        double width = SharedPeopleGraphComponent.LabelWidthPx(text);

        // Assert
        width.Should().BeApproximately(expected, 1e-9);
    }

    // A group's label stands to the right of its square.
    private static (double Left, double Right, double Top, double Bottom) BoxOf(JsonElement node)
    {
        double x = node.GetProperty("x").GetDouble() / LayoutScale * FrameHeightPx;
        double y = node.GetProperty("y").GetDouble() / LayoutScale * FrameHeightPx;
        double half = node.GetProperty("symbolSize").GetDouble() / 2;
        double labelWidth = SharedPeopleGraphComponent.LabelWidthPx(node.GetProperty("name").GetString()!);
        return (x - half, x + half + LabelDistancePx + labelWidth, y - half, y + half);
    }
}
