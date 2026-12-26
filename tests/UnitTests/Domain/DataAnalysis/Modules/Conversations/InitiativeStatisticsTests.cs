using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Conversations;

public class InitiativeStatisticsTests
{
    private static readonly TimeSpan Threshold = StatisticsConstants.Initiative.DefaultGapThreshold;
    private static readonly DateTime BaseDate = new(2024, 1, 15, 10, 0, 0);

    [Fact]
    public void InitiativeStatistics_EmptyMessages_ShouldHaveNoInitiatives()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var statistics = AnalysisModules.Initiatives(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.TotalInitiatives.Should().Be(0);
        statistics.UsersResults.Should().OnlyContain(result => result.InitiativesCount == 0 && result.InitiativesPercentage == 0);
        statistics.GapThreshold.Should().Be(TimeSpan.FromHours(6));
    }

    [Fact]
    public void InitiativeStatistics_SingleMessage_ShouldCountAsInitiative()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = BaseDate }
        };

        // Act
        var statistics = AnalysisModules.Initiatives(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.TotalInitiatives.Should().Be(1);
        var u1 = statistics.UsersResults.Single(r => r.UserId == "u1");
        u1.InitiativesCount.Should().Be(1);
        u1.InitiativesPercentage.Should().Be(100);
    }

    [Fact]
    public void InitiativeStatistics_SingleUser_ShouldHaveAllInitiatives()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = BaseDate },
            new() { MessageId = "2", FromId = "u1", Date = BaseDate.Add(Threshold).AddHours(1) },
            new() { MessageId = "3", FromId = "u1", Date = BaseDate.Add(Threshold * 2).AddHours(2) }
        };
        var users = new List<User> { new() { Id = "u1", FirstName = "Solo" } };

        // Act
        var statistics = AnalysisModules.Initiatives(messages, users);

        // Assert
        statistics.TotalInitiatives.Should().Be(3);
        statistics.UsersResults.Single().InitiativesPercentage.Should().Be(100);
    }

    [Fact]
    public void InitiativeStatistics_GapBelowThreshold_ShouldNotCountInitiative()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = BaseDate },
            new() { MessageId = "2", FromId = "u2", Date = BaseDate.Add(Threshold).AddMinutes(-1) }
        };

        // Act
        var statistics = AnalysisModules.Initiatives(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.TotalInitiatives.Should().Be(1);
        statistics.UsersResults.Single(r => r.UserId == "u1").InitiativesCount.Should().Be(1);
        statistics.UsersResults.Single(r => r.UserId == "u2").InitiativesCount.Should().Be(0);
    }

    [Fact]
    public void InitiativeStatistics_GapExactlyAtThreshold_ShouldCountInitiative()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = BaseDate },
            new() { MessageId = "2", FromId = "u2", Date = BaseDate.Add(Threshold) }
        };

        // Act
        var statistics = AnalysisModules.Initiatives(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.TotalInitiatives.Should().Be(2);
        statistics.UsersResults.Single(r => r.UserId == "u1").InitiativesCount.Should().Be(1);
        statistics.UsersResults.Single(r => r.UserId == "u2").InitiativesCount.Should().Be(1);
    }

    [Fact]
    public void InitiativeStatistics_FivePauses_ShouldDistributeInitiativesCorrectly()
    {
        // Arrange — u1 opens, then five pauses with starters u2, u1, u2, u2, u1.
        var date = BaseDate;
        var messages = new List<Message>
        {
            new() { MessageId = "0", FromId = "u1", Date = date }
        };

        string[] startersAfterPause = ["u2", "u1", "u2", "u2", "u1"];
        for (int i = 0; i < startersAfterPause.Length; i++)
        {
            date = date.Add(Threshold).AddMinutes(10);
            messages.Add(new Message { MessageId = $"p{i}", FromId = startersAfterPause[i], Date = date });
        }

        // Act
        var statistics = AnalysisModules.Initiatives(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.TotalInitiatives.Should().Be(6);
        statistics.UsersResults.Single(r => r.UserId == "u1").InitiativesCount.Should().Be(3);
        statistics.UsersResults.Single(r => r.UserId == "u2").InitiativesCount.Should().Be(3);
        statistics.UsersResults.Single(r => r.UserId == "u1").InitiativesPercentage.Should().BeApproximately(50, 0.001);
    }

    [Fact]
    public void InitiativeStatistics_ResultsOrderedByCountDescending()
    {
        // Arrange — u2 opens once, u1 reopens three times after pauses.
        var date = BaseDate;
        var messages = new List<Message>
        {
            new() { MessageId = "0", FromId = "u2", Date = date },
            new() { MessageId = "1", FromId = "u1", Date = date.Add(Threshold).AddMinutes(5) },
            new() { MessageId = "2", FromId = "u1", Date = date.Add(Threshold * 2).AddMinutes(10) },
            new() { MessageId = "3", FromId = "u1", Date = date.Add(Threshold * 3).AddMinutes(15) }
        };

        // Act
        var statistics = AnalysisModules.Initiatives(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.UsersResults[0].UserId.Should().Be("u1");
        statistics.UsersResults[0].InitiativesCount.Should().Be(3);
        statistics.UsersResults[1].UserId.Should().Be("u2");
        statistics.UsersResults[1].InitiativesCount.Should().Be(1);
    }

    [Fact]
    public void InitiativeStatistics_UnknownFromId_ShouldNotAppearInResults()
    {
        // Arrange — "ghost" is counted in TotalInitiatives but not in per-user results.
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "ghost", Date = BaseDate },
            new() { MessageId = "2", FromId = "u1", Date = BaseDate.Add(Threshold).AddMinutes(5) }
        };

        // Act
        var statistics = AnalysisModules.Initiatives(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.TotalInitiatives.Should().Be(2);
        statistics.UsersResults.Should().HaveCount(2);
        statistics.UsersResults.Sum(r => r.InitiativesCount).Should().Be(1);
    }

    private static Message NoAuthor(string id, DateTime date) => new()
    {
        MessageId = id,
        Date = date,
        ServiceAction = new MessageServiceAction { Type = MembershipEventType.Joined },
    };

    private static int InitiativesOf(InitiativeStatistics statistics, string userId) =>
        statistics.UsersResults.Single(result => result.UserId == userId).InitiativesCount;

    [Fact]
    public void InitiativeStatistics_LineWithNoAuthorAfterASilence_LeavesTheInitiativeToTheMessageRightAfterIt()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u2", Date = BaseDate },
            NoAuthor("2", BaseDate.AddHours(7)),
            new() { MessageId = "3", FromId = "u1", Date = BaseDate.AddHours(7).AddMinutes(5) },
        };

        // Act
        var statistics = AnalysisModules.Initiatives(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.TotalInitiatives.Should().Be(2);
        InitiativesOf(statistics, "u1").Should().Be(1);
    }

    [Fact]
    public void InitiativeStatistics_LineWithNoAuthorInsideASilence_DoesNotBreakIt()
    {
        // Arrange — four hours on either side of the line, eight between the two messages.
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = BaseDate },
            new() { MessageId = "2", Date = BaseDate.AddHours(4) },
            new() { MessageId = "3", FromId = "u2", Date = BaseDate.AddHours(8) },
        };

        // Act
        var statistics = AnalysisModules.Initiatives(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.TotalInitiatives.Should().Be(2);
        InitiativesOf(statistics, "u2").Should().Be(1);
    }

    [Fact]
    public void InitiativeStatistics_LineWithNoAuthorFirstInTheHistory_LeavesTheOpenerToTheFirstMessage()
    {
        // Arrange
        var messages = new List<Message>
        {
            NoAuthor("1", BaseDate),
            new() { MessageId = "2", FromId = "u1", Date = BaseDate.AddMinutes(5) },
            new() { MessageId = "3", FromId = "u2", Date = BaseDate.AddMinutes(6) },
        };

        // Act
        var statistics = AnalysisModules.Initiatives(messages, TestUsers.AliceAndBob());

        // Assert
        statistics.TotalInitiatives.Should().Be(1);
        InitiativesOf(statistics, "u1").Should().Be(1);
    }
}
