using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class ShownPeriodTests
{
    private static readonly DateOnly Today = new(2026, 10, 28);

    private static readonly DateTime[] MonthsAroundTheNewYear = [new(2024, 11, 1), new(2024, 12, 1), new(2025, 1, 1)];

    [Fact]
    public void StepsOf_AClosedPeriod_LeavesOutTheStepItsLastNightOpens()
    {
        // Arrange
        var shown = new ShownPeriod(AnalysisPeriod.OfYear(2024), Today);

        // Act
        var steps = shown.StepsOf(MonthsAroundTheNewYear, month => month);

        // Assert
        steps.Should().Equal(new DateTime(2024, 11, 1), new DateTime(2024, 12, 1));
        shown.HoldsADayOf(2024).Should().BeTrue();
        shown.HoldsADayOf(2025).Should().BeFalse();
        shown.HoldsADayOf(2023).Should().BeFalse();
    }

    [Fact]
    public void StepsOf_AllTime_KeepsEveryStep() =>
        ShownPeriod.AllTimeAsOf(Today).StepsOf(MonthsAroundTheNewYear, month => month).Should().Equal(MonthsAroundTheNewYear);

    [Fact]
    public void StepsOf_AnOpenPeriod_KeepsTheStepOfToday()
    {
        // Arrange
        var firstOfJanuary = new ShownPeriod(AnalysisPeriod.LastThreeMonths, new DateOnly(2025, 1, 1));

        // Act & Assert
        firstOfJanuary.StepsOf(MonthsAroundTheNewYear, month => month).Should().Equal(MonthsAroundTheNewYear);
    }
}
