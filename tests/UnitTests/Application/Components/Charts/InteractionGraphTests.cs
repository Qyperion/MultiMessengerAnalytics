using AwesomeAssertions;

using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Text.Json;

using Xunit;

using static MultiMessengerAnalytics.Application.Components.Charts.InteractionGraphComponent;
using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class InteractionGraphTests
{
    [Fact]
    public void WritesANodePerMemberAndAnEdgePerPair()
    {
        // Act
        var json = Write(new GraphProbe().Options);

        // Assert
        var series = json.GetProperty("series");
        series.GetProperty("type").GetString().Should().Be("graph");
        series.GetProperty("data").GetArrayLength().Should().Be(3);
        series.GetProperty("links").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public void ColorsEachEdgeAsItsReplier_ThroughACategoryPerMember()
    {
        // Arrange
        var colors = new Dictionary<string, string> { ["u1"] = "#ff0000", ["u2"] = "#00ff00", ["u3"] = "#0000ff" };

        // Act
        var series = Write(new GraphProbe(colors).Options).GetProperty("series");

        // Assert
        var categoryColors = series.GetProperty("categories").EnumerateArray()
            .Select(category => category.GetProperty("itemStyle").GetProperty("color").GetString())
            .ToList();
        var nodeColors = series.GetProperty("data").EnumerateArray()
            .Select(node => (node.GetProperty("name").GetString(), categoryColors[node.GetProperty("category").GetInt32()]));
        nodeColors.Should().Equal(("User1", "#ff0000"), ("User2", "#00ff00"), ("User3", "#0000ff"));
        series.GetProperty("lineStyle").GetProperty("color").GetString().Should().Be("source");
    }

    [Fact]
    public void OutlinesEveryNameInTheCardsWhite_SoALineCrossingItStopsShortOfTheLetters()
    {
        // Act
        var label = Write(new GraphProbe().Options).GetProperty("series").GetProperty("label");

        // Assert
        label.GetProperty("textBorderColor").GetString().Should().Be(ChartNeutrals.Background);
        label.GetProperty("textBorderWidth").GetDouble().Should().BePositive();
    }

    [Fact]
    public void OfADirectedNetwork_PointsAnArrowAtTheTarget_AndKeepsTheLibraryEdgeTooltip()
    {
        // Act
        var series = Write(new GraphProbe().Options).GetProperty("series");

        // Assert
        series.GetProperty("edgeSymbol").EnumerateArray().Select(symbol => symbol.GetString()).Should().Equal("none", "arrow");
        var link = series.GetProperty("links")[0];
        (link.TryGetProperty("tooltip", out var tooltip) && tooltip.ValueKind != JsonValueKind.Null).Should().BeFalse();
    }

    [Fact]
    public void OfAnUndirectedNetwork_DrawsLinesWithoutArrows_AndNamesThePairInTheEdgeTooltip()
    {
        // Act
        var series = Write(new GraphProbe(undirected: true).Options).GetProperty("series");

        // Assert
        series.GetProperty("edgeSymbol").EnumerateArray().Select(symbol => symbol.GetString()).Should().Equal("none", "none");
        series.GetProperty("lineStyle").GetProperty("color").GetString().Should().Be(ChartNeutrals.PairLine);
        series.GetProperty("links")[0].GetProperty("tooltip").GetProperty("formatter").GetString()
            .Should().Be("User1 ⇄ User2: <b>5 replies</b>");
    }

    [Fact]
    public void OfAnUndirectedNetwork_FadesAWeakerPairLine_AndADirectedOneKeepsTheSeriesOpacity()
    {
        // Act
        var undirected = Write(new GraphProbe(undirected: true).Options).GetProperty("series").GetProperty("links");
        var directed = Write(new GraphProbe().Options).GetProperty("series").GetProperty("links");

        // Assert
        double strongest = undirected[0].GetProperty("lineStyle").GetProperty("opacity").GetDouble();
        double weakest = undirected[1].GetProperty("lineStyle").GetProperty("opacity").GetDouble();
        weakest.Should().BeGreaterThan(0).And.BeLessThan(strongest);
        Write(new GraphProbe(undirected: true).Options).GetProperty("series").GetProperty("blur").GetProperty("lineStyle")
            .GetProperty("opacity").GetDouble().Should().BeLessThan(weakest, "a hovered member's faintest line still outshows the others");
        directed.EnumerateArray()
            .Select(link => link.GetProperty("lineStyle").TryGetProperty("opacity", out var opacity) && opacity.ValueKind != JsonValueKind.Null)
            .Should().OnlyContain(hasOpacity => !hasOpacity, "a directed line's color tells its direction, so it does not fade");
    }

    [Fact]
    public void KeepsTwoMembersOfOneNameApart_LinkingEachByItsId()
    {
        // Arrange
        var names = new Dictionary<string, string>(ThreeMemberChat.Names) { ["u2"] = ThreeMemberChat.Names["u1"] };

        // Act
        var series = Write(new GraphProbe(names: names).Options).GetProperty("series");

        // Assert
        series.GetProperty("data").EnumerateArray()
            .Select(node => (node.GetProperty("id").GetString(), node.GetProperty("name").GetString()))
            .Should().Equal(("u1", "User1"), ("u2", "User1"), ("u3", "User3"));
        series.GetProperty("links").EnumerateArray()
            .Select(link => (link.GetProperty("source").GetString(), link.GetProperty("target").GetString()))
            .Should().Equal(("u1", "u2"), ("u2", "u3"));
    }

    [Fact]
    public void OfOnePair_GivesTheRowTheHeightTheLibraryTakesItFor_SoItIsDrawnAtTheLayoutsSize()
    {
        // Act
        var series = Write(new GraphProbe(edges: [new("u1", "u2", 5)]).Options).GetProperty("series");

        // Assert
        series.GetProperty("data").EnumerateArray().Select(node => node.GetProperty("y").GetDouble()).Should().OnlyContain(y => y == 500);
        series.GetProperty("preserveAspect").GetString().Should().Be("contain");
        double top = series.GetProperty("top").GetDouble(), bottom = series.GetProperty("bottom").GetDouble();
        top.Should().BeApproximately(bottom, 1e-9);
        (ChartHeightPx - top - bottom).Should().BeApproximately(2 / 1000.0 * FrameHeightPx, 1e-9);
    }

    [Fact]
    public void OfTwoSeparatePairs_KeepsTheRowsInTheFrame_TheirArrowsIncluded()
    {
        // Arrange
        const double arrowRisePx = 0.075 * FrameHeightPx;

        // Act
        var series = Write(new GraphProbe(edges: [new("u1", "u2", 5), new("u3", "u4", 3)]).Options).GetProperty("series");

        // Assert
        series.GetProperty("data").EnumerateArray().Select(node => node.GetProperty("y").GetDouble()).Should().Equal(250, 250, 750, 750);
        double top = series.GetProperty("top").GetDouble(), bottom = series.GetProperty("bottom").GetDouble();
        top.Should().Be(bottom).And.BeGreaterThan(arrowRisePx);
        (ChartHeightPx - top - bottom).Should().BeApproximately(FrameHeightPx / 2.0, 1e-9);
    }

    [Fact]
    public void OfANetworkThatFillsTheFrame_KeepsThePaddingAlone()
    {
        // Act
        var series = Write(new GraphProbe(edges: [new("u1", "u2", 5), new("u2", "u3", 2), new("u3", "u1", 1)]).Options).GetProperty("series");

        // Assert
        series.GetProperty("top").GetDouble().Should().BeApproximately(VerticalPaddingPx, 1e-9);
        series.GetProperty("bottom").GetDouble().Should().BeApproximately(VerticalPaddingPx, 1e-9);
    }

    private sealed class GraphProbe : InteractionGraphComponent
    {
        public GraphProbe(
            IReadOnlyDictionary<string, string>? colors = null, bool undirected = false, IReadOnlyDictionary<string, string>? names = null,
            IReadOnlyList<InteractionEdge>? edges = null)
        {
            Undirected = undirected;
            CountText = count => count == 1 ? "1 reply" : $"{count} replies";
            edges ??= [new InteractionEdge("u1", "u2", 5), new InteractionEdge("u2", "u3", 2)];
            NodeWeights = edges.Any(edge => edge.ToUserId == "u4")
                ? new Dictionary<string, int>(ThreeMemberChat.MessageCounts) { ["u4"] = 1 }
                : ThreeMemberChat.MessageCounts;
            Network = InteractionNetworkSelection.Of(
                edges,
                NodeWeights,
                InteractionNetworkScope.TopMembers);
            UserNames = names ?? ThreeMemberChat.Names;
            UserColors = colors ?? ThreeMemberChat.Colors;
            OnParametersSet();
        }

        public new ChartOptions? Options => base.Options;
    }
}
