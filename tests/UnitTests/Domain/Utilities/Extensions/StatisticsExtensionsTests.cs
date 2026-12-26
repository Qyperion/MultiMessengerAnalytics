using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.Utilities.Extensions;

public class StatisticsExtensionsTests
{
    [Fact]
    public void Median_OddNumberOfElements_ShouldReturnMiddleElement()
    {
        // Arrange
        var numbers = new[] { 5, 1, 3, 4, 2 };

        // Act
        var median = numbers.Median(x => x);

        // Assert
        median.Should().Be(3);
    }

    [Fact]
    public void Median_EvenNumberOfElements_ShouldAverageTheTwoMiddleElements()
    {
        // Arrange
        var numbers = new[] { 4, 1, 3, 2 };

        // Act
        var median = numbers.Median(x => x);

        // Assert
        median.Should().Be(2.5);
    }

    [Fact]
    public void Median_SingleElement_ShouldReturnThatElement()
    {
        // Arrange
        var numbers = new[] { 42 };

        // Act
        var median = numbers.Median(x => x);

        // Assert
        median.Should().Be(42);
    }

    [Fact]
    public void Median_TwoElements_ShouldAverageThem()
    {
        // Arrange
        var numbers = new[] { 10, 1 };

        // Act
        var median = numbers.Median(x => x);

        // Assert
        median.Should().Be(5.5);
    }

    [Fact]
    public void Median_DoubleSelector_AveragesTheTwoMiddleElements()
    {
        // Arrange
        var numbers = new[] { 1.0, 2.0, 3.0, 4.0 };

        // Act
        var median = numbers.Median(x => x);

        // Assert
        median.Should().Be(2.5);
    }

    [Fact]
    public void Median_TimeSpanSelector_AveragesTheTwoMiddleTicks()
    {
        // Arrange
        var spans = new[]
        {
            TimeSpan.FromMinutes(2),
            TimeSpan.FromMinutes(4),
            TimeSpan.FromMinutes(8),
            TimeSpan.FromMinutes(10),
        };

        // Act
        var median = spans.Median(x => x);

        // Assert
        median.Should().Be(TimeSpan.FromMinutes(6));
    }

    [Fact]
    public void Median_EmptyCollection_ReturnsDefaultWithoutThrowing()
    {
        // Arrange
        var numbers = Array.Empty<int>();

        // Act
        var median = numbers.Median(x => x);

        // Assert
        median.Should().Be(default);
    }
}
