using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Core;

public class BusiestBinTests
{
    [Fact]
    public void Of_TieGoesToTheEarliestBin()
    {
        // Arrange
        var counts = new int[24];
        counts[21] = 5;
        counts[9] = 5;
        counts[14] = 4;

        // Act
        int busiest = BusiestBin.Of(counts);

        // Assert
        busiest.Should().Be(9);
    }

    [Fact]
    public void Of_AllZeros_IsTheFirstBin()
    {
        BusiestBin.Of(new int[7]).Should().Be(0);
    }
}
