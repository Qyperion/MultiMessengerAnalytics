using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public class MonthlyActivityAxisTests
{
    private static readonly DateTime First = new(2023, 11, 20, 9, 30, 0);
    private static readonly DateTime Last = new(2024, 5, 3);

    private static ChatSummaryMonthlyActivity Month(int year, int month, int messages) =>
        new() { Year = year, Month = month, MessagesCount = messages };

    [Fact]
    public void Between_Months_HoldsEveryMonth_AndASilentOneIsZero()
    {
        // Act
        var axis = MonthlyActivityAxis.Between(First, Last, ActivityChartGrouping.Month);

        // Assert
        axis.PeriodStarts.Should().HaveCount(7).And.StartWith(new DateTime(2023, 11, 1)).And.EndWith(new DateTime(2024, 5, 1));
        axis.Totals([Month(2023, 11, 4), Month(2024, 1, 6)], month => month.MessagesCount).Should().Equal(4, 0, 6, 0, 0, 0, 0);
    }

    [Theory]
    [InlineData(ActivityChartGrouping.Quarter, new[] { 5, 7, 2 })]
    [InlineData(ActivityChartGrouping.Year, new[] { 5, 9 })]
    public void Totals_OfALongerPeriod_AddItsMonthsUp(ActivityChartGrouping grouping, int[] expected)
    {
        // Arrange
        var axis = MonthlyActivityAxis.Between(First, Last, grouping);

        // Act
        var totals = axis.Totals(
            [Month(2023, 11, 2), Month(2023, 12, 3), Month(2024, 1, 6), Month(2024, 3, 1), Month(2024, 5, 2)], month => month.MessagesCount);

        // Assert
        totals.Should().Equal(expected);
    }

    [Fact]
    public void Totals_AddTheSameMonthOfSeveralChats_AndLeaveOutAMonthPastTheAxis()
    {
        // Arrange
        var axis = MonthlyActivityAxis.Between(new DateTime(2024, 1, 1), new DateTime(2024, 2, 1), ActivityChartGrouping.Month);

        // Act
        var totals = axis.Totals([Month(2023, 12, 100), Month(2024, 1, 3), Month(2024, 1, 4), Month(2024, 3, 100)], month => month.MessagesCount);

        // Assert
        totals.Should().Equal(7, 0);
    }

    [Theory]
    [InlineData(ActivityChartGrouping.Day)]
    [InlineData(ActivityChartGrouping.Week)]
    public void Between_APeriodShorterThanAMonth_Throws(ActivityChartGrouping grouping)
    {
        // Act
        var act = () => MonthlyActivityAxis.Between(First, Last, grouping);

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Empty_HasNoPeriods()
    {
        MonthlyActivityAxis.Empty.PeriodStarts.Should().BeEmpty();
        MonthlyActivityAxis.Empty.Totals([Month(2024, 1, 3)], month => month.MessagesCount).Should().BeEmpty();
    }
}
