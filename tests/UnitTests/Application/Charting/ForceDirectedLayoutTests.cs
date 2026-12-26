using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class ForceDirectedLayoutTests
{
    private const double Aspect = 3.0;

    // Two tight pairs (0–1, 2–3), a loose link between them and one node with no link at all.
    private static readonly GraphLink[] Links =
    [
        new(0, 1, 50), new(1, 0, 40), new(2, 3, 30), new(3, 2, 30), new(1, 2, 1),
    ];

    [Fact]
    public void Arrange_DrawsTheSamePictureEveryTime()
    {
        // Act
        var first = ForceDirectedLayout.Arrange(5, Links, Aspect);
        var second = ForceDirectedLayout.Arrange(5, Links, Aspect);

        // Assert
        second.Should().Equal(first);
    }

    [Fact]
    public void Arrange_StretchesThePositionsToFillTheFrame()
    {
        // Act
        var points = ForceDirectedLayout.Arrange(5, Links, Aspect);

        // Assert
        points.Min(point => point.X).Should().BeApproximately(0, 1e-9);
        points.Max(point => point.X).Should().BeApproximately(Aspect, 1e-9);
        points.Min(point => point.Y).Should().BeApproximately(0, 1e-9);
        points.Max(point => point.Y).Should().BeApproximately(1, 1e-9);
    }

    [Fact]
    public void Arrange_KeepsLinkedNodesCloserThanUnlinkedOnes()
    {
        // Act
        var points = ForceDirectedLayout.Arrange(5, Links, Aspect);

        // Assert
        Distance(points[0], points[1]).Should().BeLessThan(Distance(points[0], points[3]));
        Distance(points[2], points[3]).Should().BeLessThan(Distance(points[0], points[3]));
    }

    [Fact]
    public void Arrange_CentersALoneNode()
    {
        // Act
        var points = ForceDirectedLayout.Arrange(1, [], Aspect);

        // Assert
        points.Should().Equal(new GraphPoint(Aspect / 2, 0.5));
    }

    [Fact]
    public void Arrange_PutsTwoSeparatePairsOnRowsOfTheirOwn()
    {
        // Act
        var points = ForceDirectedLayout.Arrange(4, [new(0, 1, 50), new(1, 0, 40), new(2, 3, 5)], Aspect);

        // Assert
        points.Select(point => point.Y).Should().Equal(0.25, 0.25, 0.75, 0.75);
        Distance(points[0], points[1]).Should().BeApproximately(1, 1e-9);
        Distance(points[2], points[3]).Should().BeApproximately(1, 1e-9);
        points.Average(point => point.X).Should().BeApproximately(Aspect / 2, 1e-9);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public void Arrange_CentersAChainInOneRow_ItsNeighborsSideBySide(int nodeCount)
    {
        // Arrange
        var chain = Enumerable.Range(1, nodeCount - 1).Select(node => new GraphLink(node - 1, node, node)).ToList();

        // Act
        var points = ForceDirectedLayout.Arrange(nodeCount, chain, Aspect);

        // Assert
        points.Should().OnlyContain(point => point.Y == 0.5 && point.X >= 0 && point.X <= Aspect);
        points.Average(point => point.X).Should().BeApproximately(Aspect / 2, 1e-9);
        var steps = chain.Select(link => Math.Abs(points[link.Source].X - points[link.Target].X)).ToList();
        steps.Should().OnlyContain(step => step > 0 && Math.Abs(step - steps[0]) < 1e-9);
    }

    private const double FrameHeightPx = 500;
    private const double GapPx = 4;
    private const int HubSizePx = 30;

    // Two hubs of the very same five nodes, which the layout alone puts on one spot.
    private static readonly GraphLink[] TwinHubs =
        [.. Enumerable.Range(2, 5).SelectMany(node => new GraphLink[] { new(node, 0, 1), new(node, 1, 1) })];

    private static readonly NodeBox[] TwinHubBoxes = [.. Enumerable.Range(0, 7).Select(node => NodeBox.Symbol(node < 2 ? HubSizePx : 10))];

    [Fact]
    public void Separate_PushesCoincidingNodesApartByTheirSymbolsAndTheGap()
    {
        // Arrange
        GraphPoint[] stacked = [new(1, 0.5), new(1, 0.5), new(2.5, 0.2)];

        // Act
        var points = ForceDirectedLayout.Separate(stacked, [.. stacked.Select(_ => NodeBox.Symbol(HubSizePx))], Aspect, FrameHeightPx, GapPx);

        // Assert
        double apartPx = Math.Max(Math.Abs(points[0].X - points[1].X), Math.Abs(points[0].Y - points[1].Y)) * FrameHeightPx;
        apartPx.Should().BeGreaterThanOrEqualTo(HubSizePx + GapPx - 1e-6);
        points[2].Should().Be(stacked[2]);
    }

    [Fact]
    public void Separate_DrawsTheSamePictureEveryTime()
    {
        // Arrange
        var arranged = ForceDirectedLayout.Arrange(7, TwinHubs, Aspect);

        // Act
        var first = ForceDirectedLayout.Separate(arranged, TwinHubBoxes, Aspect, FrameHeightPx, GapPx);
        var second = ForceDirectedLayout.Separate(arranged, TwinHubBoxes, Aspect, FrameHeightPx, GapPx);

        // Assert
        second.Should().Equal(first);
    }

    [Fact]
    public void Separate_KeepsEveryNodeInTheFrame_WhenTheBoxesCannotAllFit()
    {
        // Arrange
        var crowded = Enumerable.Repeat(new GraphPoint(Aspect / 2, 0.5), 40).ToList();
        var boxes = Enumerable.Repeat(NodeBox.Symbol(200), 40).ToList();

        // Act
        var points = ForceDirectedLayout.Separate(crowded, boxes, Aspect, FrameHeightPx, GapPx);

        // Assert
        points.Should().OnlyContain(point => point.X >= 0 && point.X <= Aspect && point.Y >= 0 && point.Y <= 1);
    }

    [Fact]
    public void Separate_LeavesNodesThatDoNotTouchWhereTheyAre()
    {
        // Arrange
        GraphPoint[] apart = [new(0.2, 0.2), new(2.5, 0.8), new(1.5, 0.5)];

        // Act
        var points = ForceDirectedLayout.Separate(apart, [.. apart.Select(_ => NodeBox.Symbol(20))], Aspect, FrameHeightPx, GapPx);

        // Assert
        points.Should().Equal(apart);
    }

    private static double Distance(GraphPoint a, GraphPoint b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
}
