using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class MonthAxisTests
{
    private sealed record Point(int Year, int Month, int Count);

    [Fact]
    public void Fill_KeepsEveryMonthBetweenTheEnds_AcrossAYearBoundary_WithNullForTheQuietOnes()
    {
        // Arrange
        Point[] points = [new(2019, 11, 3), new(2020, 2, 5)];

        // Act
        var filled = MonthAxis.Fill(points, point => (point.Year, point.Month));

        // Assert
        filled.Select(month => month.Month).Should().Equal(
            new DateTime(2019, 11, 1), new DateTime(2019, 12, 1), new DateTime(2020, 1, 1), new DateTime(2020, 2, 1));
        filled.Select(month => month.Point?.Count).Should().Equal(3, null, null, 5);
    }

    [Fact]
    public void Fill_ThroughALaterMoment_RunsOnToItsMonth_AndAnEarlierOneCutsNothing()
    {
        // Arrange
        Point[] points = [new(2019, 11, 3), new(2019, 12, 5)];

        // Act
        var further = MonthAxis.Fill(points, point => (point.Year, point.Month), new DateTime(2020, 2, 14, 18, 0, 0));
        var earlier = MonthAxis.Fill(points, point => (point.Year, point.Month), new DateTime(2019, 11, 20));

        // Assert
        further.Select(month => month.Point?.Count).Should().Equal(3, 5, null, null);
        further[^1].Month.Should().Be(new DateTime(2020, 2, 1));
        earlier.Should().HaveCount(2);
    }

    private sealed record DensePoint(DateTime Start, int Count);

    [Fact]
    public void Trim_CutsTheQuietEnds_AndLeavesAQuietMonthBetweenNull()
    {
        // Arrange
        DensePoint[] months =
        [
            new(new DateTime(2019, 10, 1), 0), new(new DateTime(2019, 11, 1), 3), new(new DateTime(2019, 12, 1), 0),
            new(new DateTime(2020, 1, 1), 5), new(new DateTime(2020, 2, 1), 0),
        ];

        // Act
        var trimmed = MonthAxis.Trim(months, month => month.Start, month => month.Count > 0);

        // Assert
        trimmed.Select(month => month.Month).Should().Equal(
            new DateTime(2019, 11, 1), new DateTime(2019, 12, 1), new DateTime(2020, 1, 1));
        trimmed.Select(month => month.Point?.Count).Should().Equal(3, null, 5);
    }

    [Fact]
    public void Trim_OfOnlyQuietMonths_IsEmpty()
    {
        // Arrange
        DensePoint[] months = [new(new DateTime(2019, 10, 1), 0), new(new DateTime(2019, 11, 1), 0)];

        // Act
        var trimmed = MonthAxis.Trim(months, month => month.Start, month => month.Count > 0);

        // Assert
        trimmed.Should().BeEmpty();
    }

    [Fact]
    public void Fill_OfNothing_IsEmpty()
    {
        // Act
        var filled = MonthAxis.Fill(Array.Empty<Point>(), point => (point.Year, point.Month));

        // Assert
        filled.Should().BeEmpty();
    }
}
