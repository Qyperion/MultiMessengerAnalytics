using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.Utilities.Extensions;

public class DateTimeExtensionsTests
{
    [Fact]
    public void MonthIndex_CountsConsecutiveMonthsAcrossAYear()
    {
        // Arrange
        var december = new DateTime(2025, 12, 31, 23, 59, 0);
        var january = new DateTime(2026, 1, 1);

        // Act & Assert
        (january.MonthIndex() - december.MonthIndex()).Should().Be(1);
    }

    [Theory]
    [InlineData(2025, 11, 30, 2026, 1, 1, 2)]
    [InlineData(2026, 3, 1, 2026, 3, 31, 0)]
    [InlineData(2026, 3, 1, 2025, 3, 1, -12)]
    public void MonthsUntil_IgnoresTheDays(int fromYear, int fromMonth, int fromDay, int toYear, int toMonth, int toDay, int expected) =>
        new DateTime(fromYear, fromMonth, fromDay).MonthsUntil(new DateTime(toYear, toMonth, toDay)).Should().Be(expected);

    [Fact]
    public void StartOfMonth_OfADay_IsItsFirst() =>
        new DateOnly(2026, 2, 28).StartOfMonth().Should().Be(new DateOnly(2026, 2, 1));
}
