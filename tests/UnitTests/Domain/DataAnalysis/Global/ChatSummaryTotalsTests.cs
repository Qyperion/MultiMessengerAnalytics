using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public class ChatSummaryTotalsTests
{
    private static readonly ChatSummarySide Side = new()
    {
        MonthlyActivity =
        [
            new ChatSummaryMonthlyActivity { Year = 2022, Month = 11, MessagesCount = 4 },
            new ChatSummaryMonthlyActivity { Year = 2022, Month = 12, MessagesCount = 6 },
            new ChatSummaryMonthlyActivity { Year = 2024, Month = 1, MessagesCount = 3 },
        ],
        MessagesPerDay =
        [
            new ChatSummaryDailyCount { Date = new DateTime(2024, 1, 1), MessagesCount = 1 },
            new ChatSummaryDailyCount { Date = new DateTime(2024, 1, 5), MessagesCount = 2 },
            new ChatSummaryDailyCount { Date = new DateTime(2024, 1, 9), MessagesCount = 4 },
        ],
    };

    [Fact]
    public void MessagesIn_SumsTheMonthsOfTheYear_AndASilentYearHasNone()
    {
        // Act & Assert
        Side.MessagesIn(2022).Should().Be(10);
        Side.MessagesIn(2023).Should().Be(0);
    }

    [Fact]
    public void MessagesByYear_HoldsOnlyTheYearsWithMonths_Ascending()
    {
        // Act
        var byYear = Side.MessagesByYear();

        // Assert
        byYear.Should().Equal(new Dictionary<int, int> { [2022] = 10, [2024] = 3 });
        byYear.Keys.Should().BeInAscendingOrder();
    }

    [Fact]
    public void MessagesBetween_CountsBothDays()
    {
        // Act & Assert
        Side.MessagesBetween(new DateTime(2024, 1, 5), new DateTime(2024, 1, 9)).Should().Be(6);
    }
}
