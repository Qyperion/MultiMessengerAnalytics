using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Conversations;

public class DialogSessionStatisticsTests
{
    private static readonly TimeSpan Threshold = StatisticsConstants.Sessions.DefaultPauseThreshold;
    private static readonly DateTime BaseDate = new(2024, 1, 15, 10, 0, 0);

    [Fact]
    public void DialogSessionStatistics_EmptyMessages_ShouldHaveNoSessions()
    {
        // Arrange
        var messages = Array.Empty<Message>();

        // Act
        var statistics = new DialogSessionStatistics(messages, new StatisticsConfiguration());

        // Assert
        statistics.SessionsCount.Should().Be(0);
        statistics.Sessions.Should().BeEmpty();
        statistics.AverageMessagesPerSession.Should().Be(0);
        statistics.MedianMessagesPerSession.Should().Be(0);
        statistics.AverageSessionDuration.Should().Be(TimeSpan.Zero);
        statistics.MedianSessionDuration.Should().Be(TimeSpan.Zero);
        statistics.PauseThreshold.Should().Be(TimeSpan.FromMinutes(60));
    }

    [Fact]
    public void DialogSessionStatistics_SingleMessage_ShouldHaveOneSessionWithZeroDuration()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = BaseDate }
        };

        // Act
        var statistics = new DialogSessionStatistics(messages, new StatisticsConfiguration());

        // Assert
        statistics.SessionsCount.Should().Be(1);
        statistics.Sessions[0].Duration.Should().Be(TimeSpan.Zero);
        statistics.Sessions[0].StarterUserId.Should().Be("u1");
        statistics.Sessions[0].CloserUserId.Should().Be("u1");
        statistics.Sessions[0].GapBefore.Should().BeNull();
        statistics.AverageMessagesPerSession.Should().Be(1);
    }

    [Fact]
    public void DialogSessionStatistics_GapBelowThreshold_ShouldKeepOneSession()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = BaseDate },
            new() { MessageId = "2", FromId = "u2", Date = BaseDate.Add(Threshold).AddMinutes(-1) }
        };

        // Act
        var statistics = new DialogSessionStatistics(messages, new StatisticsConfiguration());

        // Assert
        statistics.SessionsCount.Should().Be(1);
        statistics.Sessions[0].Messages.Should().HaveCount(2);
    }

    [Fact]
    public void DialogSessionStatistics_GapAboveThreshold_ShouldStartNewSession()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = BaseDate },
            new() { MessageId = "2", FromId = "u2", Date = BaseDate.Add(Threshold).AddMinutes(1) }
        };

        // Act
        var statistics = new DialogSessionStatistics(messages, new StatisticsConfiguration());

        // Assert
        statistics.SessionsCount.Should().Be(2);
        statistics.Sessions[0].Messages.Should().HaveCount(1);
        statistics.Sessions[1].Messages.Should().HaveCount(1);
        statistics.Sessions[1].GapBefore.Should().Be(Threshold.Add(TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public void DialogSessionStatistics_GapExactlyAtThreshold_ShouldStartNewSession()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = BaseDate },
            new() { MessageId = "2", FromId = "u2", Date = BaseDate.Add(Threshold) }
        };

        // Act
        var statistics = new DialogSessionStatistics(messages, new StatisticsConfiguration());

        // Assert
        statistics.SessionsCount.Should().Be(2);
    }

    [Fact]
    public void DialogSessionStatistics_ThreeBlocksWithPauses_ShouldHaveThreeSessionsWithCorrectStartersAndClosers()
    {
        // Arrange — three sessions with starters/closers u1/u2, u2/u1, u1/u1.
        var messages = new List<Message>();
        var date = BaseDate;

        for (int i = 0; i < 4; i++)
        {
            messages.Add(new Message { MessageId = $"a{i}", FromId = "u1", Date = date });
            date = date.AddMinutes(1);
        }
        messages.Add(new Message { MessageId = "a4", FromId = "u2", Date = date });

        date = date.Add(Threshold).AddMinutes(5);

        messages.Add(new Message { MessageId = "b0", FromId = "u2", Date = date });
        for (int i = 1; i < 9; i++)
        {
            date = date.AddMinutes(1);
            messages.Add(new Message { MessageId = $"b{i}", FromId = "u2", Date = date });
        }
        date = date.AddMinutes(1);
        messages.Add(new Message { MessageId = "b9", FromId = "u1", Date = date });

        date = date.Add(Threshold).AddMinutes(10);

        for (int i = 0; i < 3; i++)
        {
            messages.Add(new Message { MessageId = $"c{i}", FromId = "u1", Date = date });
            date = date.AddMinutes(1);
        }

        // Act
        var statistics = new DialogSessionStatistics(messages, new StatisticsConfiguration());

        // Assert
        statistics.SessionsCount.Should().Be(3);

        statistics.Sessions[0].Messages.Should().HaveCount(5);
        statistics.Sessions[0].StarterUserId.Should().Be("u1");
        statistics.Sessions[0].CloserUserId.Should().Be("u2");
        statistics.Sessions[0].GapBefore.Should().BeNull();

        statistics.Sessions[1].Messages.Should().HaveCount(10);
        statistics.Sessions[1].StarterUserId.Should().Be("u2");
        statistics.Sessions[1].CloserUserId.Should().Be("u1");
        statistics.Sessions[1].GapBefore.Should().NotBeNull();

        statistics.Sessions[2].Messages.Should().HaveCount(3);
        statistics.Sessions[2].StarterUserId.Should().Be("u1");
        statistics.Sessions[2].CloserUserId.Should().Be("u1");

        statistics.AverageMessagesPerSession.Should().BeApproximately((5 + 10 + 3) / 3.0, 0.001);
    }

    [Fact]
    public void DialogSessionStatistics_LengthDistribution_ShouldBucketCorrectly()
    {
        // Arrange — four sessions sized 1, 3, 8, 30 cover the first four buckets.
        var messages = new List<Message>();
        var date = BaseDate;

        void AddSession(int count)
        {
            for (int i = 0; i < count; i++)
            {
                messages.Add(new Message { MessageId = $"{date.Ticks}-{i}", FromId = "u1", Date = date });
                date = date.AddMinutes(1);
            }
            date = date.Add(Threshold).AddMinutes(5);
        }

        AddSession(1);
        AddSession(3);
        AddSession(8);
        AddSession(30);

        // Act
        var statistics = new DialogSessionStatistics(messages, new StatisticsConfiguration());

        // Assert
        statistics.SessionsCount.Should().Be(4);
        statistics.SessionLengthDistribution["1"].Should().Be(1);
        statistics.SessionLengthDistribution["2–5"].Should().Be(1);
        statistics.SessionLengthDistribution["6–15"].Should().Be(1);
        statistics.SessionLengthDistribution["16–50"].Should().Be(1);
        statistics.SessionLengthDistribution["51–200"].Should().Be(0);
        statistics.SessionLengthDistribution["201+"].Should().Be(0);
    }

    [Fact]
    public void DialogSessionStatistics_SessionsIndexed_ShouldBeSequential()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = BaseDate },
            new() { MessageId = "2", FromId = "u1", Date = BaseDate.Add(Threshold).AddMinutes(5) },
            new() { MessageId = "3", FromId = "u1", Date = BaseDate.Add(Threshold * 2).AddMinutes(10) }
        };

        // Act
        var statistics = new DialogSessionStatistics(messages, new StatisticsConfiguration());

        // Assert
        statistics.Sessions.Select(s => s.Index).Should().Equal(0, 1, 2);
    }

    [Fact]
    public void DialogSessionStatistics_LengthDistribution_ShouldFillLargeBuckets()
    {
        // Arrange — sessions of 60 and 220 messages populate the "51–200" and "201+" buckets.
        var messages = new List<Message>();
        var date = BaseDate;

        void AddSession(int count)
        {
            for (int i = 0; i < count; i++)
            {
                messages.Add(new Message { MessageId = $"{date.Ticks}-{i}", FromId = "u1", Date = date });
                date = date.AddSeconds(1);
            }
            date = date.Add(Threshold).AddMinutes(5);
        }

        AddSession(60);
        AddSession(220);

        // Act
        var statistics = new DialogSessionStatistics(messages, new StatisticsConfiguration());

        // Assert
        statistics.SessionsCount.Should().Be(2);
        statistics.SessionLengthDistribution["1"].Should().Be(0);
        statistics.SessionLengthDistribution["2–5"].Should().Be(0);
        statistics.SessionLengthDistribution["6–15"].Should().Be(0);
        statistics.SessionLengthDistribution["16–50"].Should().Be(0);
        statistics.SessionLengthDistribution["51–200"].Should().Be(1);
        statistics.SessionLengthDistribution["201+"].Should().Be(1);
    }

    [Fact]
    public void DialogSessionStatistics_DurationDistribution_CountsSessionsByDurationWithExclusiveUpperBounds()
    {
        // Arrange — sessions lasting 0 min, exactly 5 min, 45 min and 7 h.
        var messages = new List<Message>();
        var date = BaseDate;

        void AddSession(int count, TimeSpan step)
        {
            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                    date = date.Add(step);
                messages.Add(new Message { MessageId = $"{date.Ticks}-{i}", FromId = "u1", Date = date });
            }
            date = date.Add(Threshold).AddMinutes(5);
        }

        AddSession(1, TimeSpan.Zero);
        AddSession(2, TimeSpan.FromMinutes(5));
        AddSession(4, TimeSpan.FromMinutes(15));
        AddSession(15, TimeSpan.FromMinutes(30));

        // Act
        var statistics = new DialogSessionStatistics(messages, new StatisticsConfiguration());

        // Assert
        statistics.SessionsCount.Should().Be(4);
        statistics.SessionDurationDistribution.Select(bar => bar.FromMinutes).Should().Equal(0, 5, 15, 30, 60, 180, 360);
        statistics.SessionDurationDistribution.Select(bar => bar.Count).Should().Equal(1, 1, 0, 1, 0, 0, 1);
    }

    [Fact]
    public void DialogSessionStatistics_DurationDistribution_WithoutSessions_KeepsEveryBucketAtZero()
    {
        // Act
        var statistics = new DialogSessionStatistics(Array.Empty<Message>(), new StatisticsConfiguration());

        // Assert
        statistics.SessionDurationDistribution.Should().HaveCount(7);
        statistics.SessionDurationDistribution.Should().OnlyContain(bar => bar.Count == 0);
    }

    private static Message Joined(string id, DateTime date) => new()
    {
        MessageId = id,
        Date = date,
        ServiceAction = new MessageServiceAction { Type = MembershipEventType.Joined },
    };

    private static Message Pinned(string id, DateTime date) => new() { MessageId = id, Date = date };

    [Fact]
    public void DialogSessionStatistics_LinesWithNoAuthorAroundASession_StayOutOfIt()
    {
        // Arrange
        var messages = new List<Message>
        {
            Joined("1", BaseDate),
            new() { MessageId = "2", FromId = "u1", Date = BaseDate.AddMinutes(1) },
            new() { MessageId = "3", FromId = "u2", Date = BaseDate.AddMinutes(2) },
            Joined("4", BaseDate.AddMinutes(3)),
        };

        // Act
        var statistics = new DialogSessionStatistics(messages, new StatisticsConfiguration());

        // Assert
        var session = statistics.Sessions.Should().ContainSingle().Subject;
        session.Messages.Select(message => message.MessageId).Should().Equal("2", "3");
        session.Start.Should().Be(BaseDate.AddMinutes(1));
        session.End.Should().Be(BaseDate.AddMinutes(2));
        session.StarterUserId.Should().Be("u1");
        session.CloserUserId.Should().Be("u2");
    }

    [Fact]
    public void DialogSessionStatistics_LineWithNoAuthorAfterAPause_DoesNotOpenTheNextSession()
    {
        // Arrange
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = BaseDate },
            Pinned("2", BaseDate.AddHours(2)),
            new() { MessageId = "3", FromId = "u2", Date = BaseDate.AddHours(2).AddMinutes(5) },
        };

        // Act
        var statistics = new DialogSessionStatistics(messages, new StatisticsConfiguration());

        // Assert
        statistics.SessionsCount.Should().Be(2);
        var second = statistics.Sessions[1];
        second.Start.Should().Be(BaseDate.AddHours(2).AddMinutes(5));
        second.Messages.Should().ContainSingle().Which.MessageId.Should().Be("3");
        second.GapBefore.Should().Be(TimeSpan.FromHours(2) + TimeSpan.FromMinutes(5));
        statistics.AverageMessagesPerSession.Should().Be(1);
    }

    [Fact]
    public void DialogSessionStatistics_LineWithNoAuthorInsideAPause_DoesNotBreakIt()
    {
        // Arrange — 40 minutes on either side of the line, 80 between the two messages.
        var messages = new List<Message>
        {
            new() { MessageId = "1", FromId = "u1", Date = BaseDate },
            Joined("2", BaseDate.Add(Threshold * 2 / 3)),
            new() { MessageId = "3", FromId = "u2", Date = BaseDate.Add(Threshold * 4 / 3) },
        };

        // Act
        var statistics = new DialogSessionStatistics(messages, new StatisticsConfiguration());

        // Assert
        statistics.SessionsCount.Should().Be(2);
        statistics.Sessions[1].GapBefore.Should().Be(Threshold * 4 / 3);
    }

    [Fact]
    public void DialogSessionStatistics_LinesWithNoAuthorOnly_MakeNoSession()
    {
        // Arrange
        var messages = new List<Message> { Joined("1", BaseDate), Pinned("2", BaseDate.AddHours(3)) };

        // Act
        var statistics = new DialogSessionStatistics(messages, new StatisticsConfiguration());

        // Assert
        statistics.Sessions.Should().BeEmpty();
        statistics.AverageMessagesPerSession.Should().Be(0);
        statistics.SessionLengthDistribution.Values.Should().OnlyContain(count => count == 0);
    }
}
