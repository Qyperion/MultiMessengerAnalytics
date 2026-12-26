using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Time;

public class YearOverYearStatisticsTests
{
    private static Message MakeMessage(int year, int month, int day, int messageId)
    {
        return new Message
        {
            MessageId = messageId.ToString(CultureInfo.InvariantCulture),
            FromId = "u1",
            Date = new DateTime(year, month, day),
            Text = "x",
        };
    }

    [Fact]
    public void YoY_EmptyMessages_ShouldHaveEmptyArrays()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var statistics = new YearOverYearStatistics(messages);

        // Assert
        statistics.ByYear.Should().BeEmpty();
        statistics.AnnualDeltas.Should().BeEmpty();
    }

    [Fact]
    public void YoY_SingleYear_ShouldHaveOneEntryAndNoDeltas()
    {
        // Arrange
        var messages = new[]
        {
            MakeMessage(2024, 1, 5, 1),
            MakeMessage(2024, 6, 10, 2),
            MakeMessage(2024, 12, 31, 3),
        };

        // Act
        var statistics = new YearOverYearStatistics(messages);

        // Assert
        statistics.ByYear.Should().HaveCount(1);
        statistics.ByYear[0].Year.Should().Be(2024);
        statistics.ByYear[0].TotalForYear.Should().Be(3);
        statistics.ByYear[0].MessagesByMonth.Should().HaveCount(12);
        statistics.AnnualDeltas.Should().BeEmpty();
    }

    [Fact]
    public void YoY_TwoYearsConsecutive_ShouldComputeOneDelta()
    {
        // Arrange — 2 messages in 2023 vs 4 in 2024 → +2 messages = +100%.
        var messages = new[]
        {
            MakeMessage(2023, 5, 1, 1),
            MakeMessage(2023, 5, 2, 2),
            MakeMessage(2024, 5, 1, 3),
            MakeMessage(2024, 5, 2, 4),
            MakeMessage(2024, 5, 3, 5),
            MakeMessage(2024, 5, 4, 6),
        };

        // Act
        var statistics = new YearOverYearStatistics(messages);

        // Assert
        statistics.ByYear.Should().HaveCount(2);
        statistics.AnnualDeltas.Should().HaveCount(1);

        var delta = statistics.AnnualDeltas[0];
        delta.FromYear.Should().Be(2023);
        delta.ToYear.Should().Be(2024);
        delta.Difference.Should().Be(2);
        delta.PercentageChange.Should().BeApproximately(100, 0.0001);
    }

    [Fact]
    public void YoY_MessagesGroupedByMonth_ShouldHaveCorrectCounts()
    {
        // Arrange
        var messages = new[]
        {
            MakeMessage(2024, 1, 1, 1),
            MakeMessage(2024, 1, 2, 2),
            MakeMessage(2024, 1, 3, 3),
            MakeMessage(2024, 7, 15, 4),
            MakeMessage(2024, 12, 25, 5),
            MakeMessage(2024, 12, 26, 6),
        };

        // Act
        var statistics = new YearOverYearStatistics(messages);

        // Assert
        var year2024 = statistics.ByYear[0];
        year2024.MessagesByMonth[0].Should().Be(3);
        year2024.MessagesByMonth[6].Should().Be(1);
        year2024.MessagesByMonth[11].Should().Be(2);
        year2024.MessagesByMonth[1].Should().Be(0);
    }

    [Fact]
    public void YoY_YearWithoutMessages_IsAYearOfZeros_AndTheDeltasRunThroughIt()
    {
        // Arrange — 2022 and 2024 have messages; 2023 has none.
        var messages = new[]
        {
            MakeMessage(2022, 6, 1, 1),
            MakeMessage(2022, 6, 2, 2),
            MakeMessage(2024, 6, 1, 3),
            MakeMessage(2024, 6, 2, 4),
            MakeMessage(2024, 6, 3, 5),
        };

        // Act
        var statistics = new YearOverYearStatistics(messages);

        // Assert
        statistics.ByYear.Select(year => year.Year).Should().Equal(2022, 2023, 2024);
        statistics.ByYear[1].TotalForYear.Should().Be(0);
        statistics.ByYear[1].MessagesByMonth.Should().HaveCount(12).And.OnlyContain(count => count == 0);

        statistics.AnnualDeltas.Select(delta => (delta.FromYear, delta.ToYear, delta.Difference))
            .Should().Equal((2022, 2023, -2), (2023, 2024, 3));
        statistics.AnnualDeltas[0].PercentageChange.Should().BeApproximately(-100, 0.0001);
        statistics.AnnualDeltas[1].PercentageChange.Should().BeNull();
    }

    [Fact]
    public void YoY_SingleYear_ShouldHaveNoDeltas()
    {
        // Arrange
        var messages = new[] { MakeMessage(2024, 1, 1, 1) };

        // Act
        var statistics = new YearOverYearStatistics(messages);

        // Assert
        statistics.AnnualDeltas.Should().BeEmpty();
    }
}
