using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Conversations;

public class ReciprocityStatisticsTests
{
    [Fact]
    public void EqualSplit_BalanceScoreIsOne()
    {
        // Arrange — 5 messages each in the same month.
        var messages = Build(("u1", 5, 1), ("u2", 5, 1));

        // Act
        var statistics = new ReciprocityStatistics(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.OverallBalanceScore.Should().BeApproximately(1.0, 0.0001);
        statistics.OverallSharePercentByUserId["u1"].Should().BeApproximately(50, 0.0001);
        statistics.OverallSharePercentByUserId["u2"].Should().BeApproximately(50, 0.0001);
    }

    [Fact]
    public void SingleUserDominates_BalanceScoreIsZero()
    {
        // Arrange — only u1 writes.
        var messages = Build(("u1", 10, 1));

        // Act
        var statistics = new ReciprocityStatistics(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.OverallBalanceScore.Should().BeApproximately(0.0, 0.0001);
        statistics.OverallSharePercentByUserId["u1"].Should().BeApproximately(100, 0.0001);
        statistics.OverallSharePercentByUserId["u2"].Should().BeApproximately(0, 0.0001);
    }

    [Fact]
    public void YearlyShares_AreBucketedByCalendarYear_AndScoredLikeTheWholeDialog()
    {
        // Arrange — 2023: u1=150, u2=50; 2024: u1=60, u2=60.
        var messages = BuildYears(("u1", 150, 2023), ("u2", 50, 2023), ("u1", 60, 2024), ("u2", 60, 2024));

        // Act
        var statistics = new ReciprocityStatistics(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.YearlyShares.Select(year => year.Year).Should().Equal(2023, 2024);
        statistics.YearlyShares[0].TotalMessages.Should().Be(200);
        statistics.YearlyShares[0].SharePercentByUserId["u1"].Should().BeApproximately(75, 0.0001);
        statistics.YearlyShares[0].BalanceScore.Should().BeApproximately(0.5, 0.0001);
        statistics.YearlyShares[1].BalanceScore.Should().BeApproximately(1.0, 0.0001);
        ReciprocityStatistics.EvennessRange(statistics.YearlyShares)!.Value.MostEven.Year.Should().Be(2024);
        ReciprocityStatistics.EvennessRange(statistics.YearlyShares)!.Value.LeastEven.Year.Should().Be(2023);
    }

    [Fact]
    public void EvenYears_LeaveOutYearsUnderTheVolumeFloor()
    {
        // Arrange — 2022 has a single message, all from u1: the least even year by score, but too small to compare.
        var floor = StatisticsConstants.Reciprocity.MinMessagesPerComparedYear;
        var messages = BuildYears(("u1", 1, 2022), ("u1", floor, 2023), ("u2", floor / 2, 2023), ("u1", floor, 2024), ("u2", floor, 2024));

        // Act
        var statistics = new ReciprocityStatistics(messages, TestUsers.AliceAndBob());

        // Assert
        ReciprocityStatistics.EvennessRange(statistics.YearlyShares)!.Value.LeastEven.Year.Should().Be(2023);
        ReciprocityStatistics.EvennessRange(statistics.YearlyShares)!.Value.MostEven.Year.Should().Be(2024);
    }

    [Fact]
    public void EvenYears_NeedTwoComparedYearsThatDiffer()
    {
        // Arrange — one year only, then two equally balanced years.
        var floor = StatisticsConstants.Reciprocity.MinMessagesPerComparedYear;
        var oneYear = BuildYears(("u1", floor, 2024), ("u2", floor, 2024));
        var twoEqualYears = BuildYears(("u1", floor, 2023), ("u2", floor, 2023), ("u1", floor, 2024), ("u2", floor, 2024));

        // Act
        var single = new ReciprocityStatistics(oneYear, TestUsers.AliceAndBob());
        var equal = new ReciprocityStatistics(twoEqualYears, TestUsers.AliceAndBob());

        // Assert
        ReciprocityStatistics.EvennessRange(single.YearlyShares).Should().BeNull();
        ReciprocityStatistics.EvennessRange(equal.YearlyShares).Should().BeNull();
    }

    private static List<Message> BuildYears(params (string UserId, int Count, int Year)[] groups) =>
        groups
            .SelectMany(group => Enumerable.Range(0, group.Count).Select(i => new Message
            {
                MessageId = Guid.NewGuid().ToString(),
                FromId = group.UserId,
                Date = new DateTime(group.Year, 3, 1, 10, 0, 0).AddMinutes(i),
                Text = "x",
            }))
            .ToList();

    private static List<Message> Build(params (string UserId, int Count, int Month)[] groups)
    {
        var messages = new List<Message>();
        foreach (var (userId, count, month) in groups)
        {
            for (int i = 0; i < count; i++)
            {
                messages.Add(new Message
                {
                    MessageId = Guid.NewGuid().ToString(),
                    FromId = userId,
                    Date = new DateTime(2024, month, 1, 10, 0, 0).AddMinutes(i),
                    Text = "x",
                });
            }
        }
        return messages;
    }
}
