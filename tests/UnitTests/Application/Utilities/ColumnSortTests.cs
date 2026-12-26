using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class ColumnSortTests
{
    [Fact]
    public void NullsLast_PutsAnUnknownCountAfterEveryKnownOne()
    {
        // Arrange
        int?[] counts = [null, 12, 0, null, 3];

        // Act
        var sorted = counts.Order(Comparer<int?>.Create(ColumnSort.NullsLast));

        // Assert
        sorted.Should().Equal(0, 3, 12, null, null);
    }

    [Fact]
    public void Numerically_PutsIdsInTheOrderOfTheirNumbers()
    {
        // Arrange
        string[] ids = ["271828182", "1414213562", "31415926", "112358132"];

        // Act
        var sorted = ids.Order(Comparer<string>.Create(ColumnSort.Numerically));

        // Assert
        sorted.Should().Equal("31415926", "112358132", "271828182", "1414213562");
    }
}
