using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Conversations;

public class MonologueStatisticsTests
{
    private static readonly DateTime BaseDate = new(2024, 1, 15, 10, 0, 0);

    private static List<Message> Sequence(string fromIds)
    {
        var list = new List<Message>(fromIds.Length);
        for (int i = 0; i < fromIds.Length; i++)
        {
            list.Add(new Message
            {
                MessageId = i.ToString(CultureInfo.InvariantCulture),
                FromId = "u" + fromIds[i],
                Date = BaseDate.AddMinutes(i)
            });
        }
        return list;
    }

    [Fact]
    public void Bucket20Plus_StartsAt21()
    {
        // Arrange — a run of exactly 20 belongs to "11–20", not "21+".
        var messages = Sequence(new string('1', 20));

        // Act
        var statistics = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob());

        // Assert
        var u1 = statistics.UsersResults.Single(r => r.UserId == "u1");
        u1.LengthBuckets["11–20"].Should().Be(1);
        u1.LengthBuckets["21+"].Should().Be(0);
    }

    [Fact]
    public void Bucket21Plus_StartsAt21()
    {
        // Arrange — a run of length 21 lands in "21+".
        var messages = Sequence(new string('1', 21));

        // Act
        var statistics = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob());

        // Assert
        var u1 = statistics.UsersResults.Single(r => r.UserId == "u1");
        u1.LengthBuckets["11–20"].Should().Be(0);
        u1.LengthBuckets["21+"].Should().Be(1);
    }

    [Fact]
    public void MonologueStatistics_SingleMessage_ShouldHaveZeroMonologues()
    {
        // Arrange
        var messages = Sequence("1");

        // Act
        var statistics = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob());

        // Assert
        var u1 = statistics.UsersResults.Single(r => r.UserId == "u1");
        u1.MonologuesCount.Should().Be(0);
        u1.LongestMonologueLength.Should().Be(0);
        u1.MonologueMessagesPercentage.Should().Be(0);
    }

    [Fact]
    public void MonologueStatistics_AlternatingPattern_ShouldFindNoMonologues()
    {
        // Arrange — ABABAB: every author switches each turn, no run reaches the min length of 3.
        var messages = Sequence("121212");

        // Act
        var statistics = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.UsersResults.Should().AllSatisfy(r =>
        {
            r.MonologuesCount.Should().Be(0);
            r.LongestMonologueLength.Should().Be(0);
            r.MonologueMessagesPercentage.Should().Be(0);
        });
    }

    [Fact]
    public void MonologueStatistics_TwoMonologuesForSameUser_AreCountedSeparately()
    {
        // Arrange — u1 has runs of length 3 and 4; u2 has a run of length 2 (below min).
        var messages = Sequence("111221111");

        // Act
        var statistics = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob());

        // Assert
        var u1 = statistics.UsersResults.Single(r => r.UserId == "u1");
        u1.MonologuesCount.Should().Be(2);
        u1.LongestMonologueLength.Should().Be(4);
        u1.AverageMonologueLength.Should().Be(3.5);
        u1.MonologueMessagesPercentage.Should().Be(100);
        u1.LengthBuckets["3–5"].Should().Be(2);
        u1.LengthBuckets["6–10"].Should().Be(0);

        var u2 = statistics.UsersResults.Single(r => r.UserId == "u2");
        u2.MonologuesCount.Should().Be(0);
        u2.LongestMonologueLength.Should().Be(0);
    }

    [Fact]
    public void MonologueStatistics_ShortRunsAtBoundary_AreNotCounted()
    {
        // Arrange — every u1-run has length 2, below the min of 3.
        var messages = Sequence("1121121");

        // Act
        var statistics = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob());

        // Assert
        var u1 = statistics.UsersResults.Single(r => r.UserId == "u1");
        u1.MonologuesCount.Should().Be(0);
        u1.MonologueMessagesPercentage.Should().Be(0);
    }

    [Fact]
    public void MonologueStatistics_RunOfExactlyMinLength_IsCounted()
    {
        // Arrange — u1 run of exactly length 3.
        var messages = Sequence("11122");

        // Act
        var statistics = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob());

        // Assert
        var u1 = statistics.UsersResults.Single(r => r.UserId == "u1");
        u1.MonologuesCount.Should().Be(1);
        u1.LongestMonologueLength.Should().Be(3);
    }

    [Fact]
    public void MonologueStatistics_PercentageReflectsMessagesInMonologuesOnly()
    {
        // Arrange — u1 runs of 3 (qualifies) and 2 (does not); u1 total = 5, in monologues = 3.
        var messages = Sequence("1112112");

        // Act
        var statistics = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob());

        // Assert
        var u1 = statistics.UsersResults.Single(r => r.UserId == "u1");
        u1.MonologuesCount.Should().Be(1);
        u1.MonologueMessagesPercentage.Should().BeApproximately(60.0, 0.001);
    }

    [Fact]
    public void MonologueStatistics_LongestRunGoesIntoCorrectBucket()
    {
        // Arrange — single u1 run of length 7.
        var messages = Sequence("11111112");

        // Act
        var statistics = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob());

        // Assert
        var u1 = statistics.UsersResults.Single(r => r.UserId == "u1");
        u1.MonologuesCount.Should().Be(1);
        u1.LongestMonologueLength.Should().Be(7);
        u1.LengthBuckets["3–5"].Should().Be(0);
        u1.LengthBuckets["6–10"].Should().Be(1);
        u1.LengthBuckets["11–20"].Should().Be(0);
        u1.LengthBuckets["21+"].Should().Be(0);
    }

    [Fact]
    public void MonologueStatistics_OrderedByMonologuesCount_Descending()
    {
        // Arrange
        var messages = Sequence("222122211122");

        // Act
        var statistics = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.UsersResults[0].UserId.Should().Be("u2");
        statistics.UsersResults[0].MonologuesCount.Should().Be(2);
        statistics.UsersResults[1].UserId.Should().Be("u1");
        statistics.UsersResults[1].MonologuesCount.Should().Be(1);
    }

    [Fact]
    public void MonologueStatistics_InvalidMinLength_ShouldThrow()
    {
        // Arrange

        // Act
        Action act = () => AnalysisModules.Monologues([], TestUsers.AliceAndBob(), new StatisticsConfiguration { MonologueMinLength = 0 });

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void MonologueStatistics_RespectsCustomMinLength()
    {
        // Arrange — u1 has a run of length 5.
        var messages = Sequence("111112");

        // Act
        var atFive = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob(), new StatisticsConfiguration { MonologueMinLength = 5 });
        var atSix = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob(), new StatisticsConfiguration { MonologueMinLength = 6 });

        // Assert
        atFive.UsersResults.Single(r => r.UserId == "u1").MonologuesCount.Should().Be(1);
        atSix.UsersResults.Single(r => r.UserId == "u1").MonologuesCount.Should().Be(0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(6)]
    public void LengthBuckets_AddUpToTheMonologuesCount_AtEveryMinimum(int minLength)
    {
        // Arrange — runs of 1, 2, 3, 4, 6 and 1 messages.
        var messages = Sequence("12211122221111112");

        // Act
        var statistics = AnalysisModules.Monologues(
            messages, TestUsers.AliceAndBob(), new StatisticsConfiguration { MonologueMinLength = minLength });

        // Assert
        statistics.UsersResults.Should().AllSatisfy(result =>
            result.LengthBuckets.Values.Sum().Should().Be(result.MonologuesCount));
    }

    [Fact]
    public void LengthBuckets_AtAMinimumOfTwo_HaveABucketForTwo()
    {
        // Arrange
        var messages = Sequence("1122");

        // Act
        var statistics = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob(), new StatisticsConfiguration { MonologueMinLength = 2 });

        // Assert
        statistics.UsersResults.Should().AllSatisfy(result => result.LengthBuckets["2"].Should().Be(1));
    }

    [Fact]
    public void LengthBuckets_AtTheDefaultMinimum_StartAtThreeToFive()
    {
        // Arrange
        var messages = Sequence("111222");

        // Act
        var statistics = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.UsersResults.Should().AllSatisfy(result =>
            result.LengthBuckets.Keys.Should().Equal("3–5", "6–10", "11–20", "21+"));
    }

    [Theory]
    [InlineData(4, "4–5", "6–10", "11–20", "21+")]
    [InlineData(5, "5", "6–10", "11–20", "21+")]
    [InlineData(7, "7–10", "11–20", "21+")]
    [InlineData(30, "30+")]
    public void LengthBuckets_StartAtTheMinimum(int minLength, params string[] labels)
    {
        // Act
        var statistics = AnalysisModules.Monologues(
            Sequence("12"), TestUsers.AliceAndBob(), new StatisticsConfiguration { MonologueMinLength = minLength });

        // Assert
        statistics.UsersResults.Should().AllSatisfy(result => result.LengthBuckets.Keys.Should().Equal(labels));
    }

    [Fact]
    public void MonologueStatistics_ServiceMessage_DoesNotBreakUserRun()
    {
        // Arrange — the empty FromId between u1 messages must be skipped, preserving the run.
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = BaseDate.AddMinutes(0) },
            new() { MessageId = "2", FromId = "u1", Date = BaseDate.AddMinutes(1) },
            new() { MessageId = "3", FromId = string.Empty, Date = BaseDate.AddMinutes(2) },
            new() { MessageId = "4", FromId = "u1", Date = BaseDate.AddMinutes(3) },
            new() { MessageId = "5", FromId = "u1", Date = BaseDate.AddMinutes(4) },
        };

        // Act
        var statistics = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob());

        // Assert
        var u1 = statistics.UsersResults.Single(r => r.UserId == "u1");
        u1.MonologuesCount.Should().Be(1);
        u1.LongestMonologueLength.Should().Be(4);
    }

    [Fact]
    public void MonologueStatistics_ServiceMessagesOnly_ProduceZeroResults()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = string.Empty, Date = BaseDate.AddMinutes(0) },
            new() { MessageId = "2", FromId = null!, Date = BaseDate.AddMinutes(1) },
        };

        // Act
        var statistics = AnalysisModules.Monologues(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.UsersResults.Should().AllSatisfy(r =>
        {
            r.MonologuesCount.Should().Be(0);
            r.LongestMonologueLength.Should().Be(0);
            r.MonologueMessagesPercentage.Should().Be(0);
        });
    }
}
