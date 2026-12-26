using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class IsolatedPointsTests
{
    [Fact]
    public void IndexesOf_AreThePointsWithAGapOrTheAxisEndOnBothSides()
    {
        // Arrange
        decimal?[] values = [4, null, 7, 8, null, 5, null, null, 2];

        // Act & Assert — a point at either end of the axis has no neighbour on that side.
        IsolatedPoints.IndexesOf(values).Should().Equal(0, 5, 8);
        IsolatedPoints.IndexesOf<double>([3]).Should().Equal(0);
    }

    [Fact]
    public void IndexesOf_AreEmpty_WhenEveryPointHasANeighbour()
    {
        // Act & Assert
        IsolatedPoints.IndexesOf<double>([1, 2, null, null, 3, 4]).Should().BeEmpty();
        IsolatedPoints.IndexesOf<double>([null, null]).Should().BeEmpty();
        IsolatedPoints.IndexesOf<double>([]).Should().BeEmpty();
    }
}
