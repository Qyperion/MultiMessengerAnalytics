using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Conversations;

public class ResponseLatencyStatisticsTests
{
    private static readonly DateTime BaseDate = new(2024, 3, 4, 10, 0, 0);

    private static Message Msg(int id, string fromId, DateTime date) => new()
    {
        MessageId = $"m{id}",
        FromId = fromId,
        Date = date,
        Text = "hi",
    };

    private static IReadOnlyList<DialogSession> SessionsOf(params Message[] messages) =>
        new DialogSessionStatistics(messages, new StatisticsConfiguration()).Sessions;

    /// <summary>u2 answers u1 after each of <paramref name="answers"/>; u1 writes again a minute later.</summary>
    private static ResponseLatencyUserResult U2AnsweringAfter(params TimeSpan[] answers)
    {
        var messages = new List<Message>();
        var now = BaseDate;
        int id = 1;
        foreach (var answer in answers)
        {
            messages.Add(Msg(id++, "u1", now));
            now += answer;
            messages.Add(Msg(id++, "u2", now));
            now = now.AddMinutes(1);
        }

        return new ResponseLatencyStatistics(SessionsOf([.. messages]), TestUsers.AliceAndBob()).ResultByUserId["u2"];
    }

    [Fact]
    public void AlternatingAuthors_CreditsResponderWithExactGaps()
    {
        // u2 answers after 2, 4, 6, 8, 10 minutes; u1's own follow-ups come 1 minute later each time.

        // Arrange
        var messages = new List<Message>();
        var now = BaseDate;
        int id = 1;
        foreach (var answerMinutes in new[] { 2, 4, 6, 8, 10 })
        {
            messages.Add(Msg(id++, "u1", now));
            now = now.AddMinutes(answerMinutes);
            messages.Add(Msg(id++, "u2", now));
            now = now.AddMinutes(1);
        }

        var latency = new ResponseLatencyStatistics(SessionsOf([.. messages]), TestUsers.AliceAndBob());

        // Act
        var u2 = latency.ResultByUserId["u2"];

        // Assert
        u2.TurnsCount.Should().Be(5);
        u2.MedianResponse.Should().Be(TimeSpan.FromMinutes(6));
        u2.MeanResponse.Should().Be(TimeSpan.FromMinutes(6));
        u2.FastestResponse.Should().Be(TimeSpan.FromMinutes(2));

        // u1 answered u2 only 4 times (the first u1 message opens the dialog), below the floor.
        var u1 = latency.ResultByUserId["u1"];
        u1.TurnsCount.Should().Be(4);
        u1.MedianResponse.Should().BeNull();
    }

    [Fact]
    public void MonologuesOnly_YieldAllNullResults()
    {
        // Arrange
        var messages = Enumerable.Range(0, 20)
            .Select(i => Msg(i, "u1", BaseDate.AddMinutes(i)))
            .ToArray();

        // Act
        var latency = new ResponseLatencyStatistics(SessionsOf(messages), TestUsers.AliceAndBob());

        // Assert
        foreach (var result in latency.UsersResults)
        {
            result.TurnsCount.Should().Be(0);
            result.MedianResponse.Should().BeNull();
            result.MeanResponse.Should().BeNull();
            result.FastestResponse.Should().BeNull();
        }
    }

    [Fact]
    public void SameAuthorRuns_ContributeNothing_GapMeasuredFromRunEnd()
    {
        // Arrange
        var messages = new[]
        {
            Msg(1, "u1", BaseDate),
            Msg(2, "u1", BaseDate.AddMinutes(10)),
            Msg(3, "u1", BaseDate.AddMinutes(20)),
            Msg(4, "u2", BaseDate.AddMinutes(23)),
        };

        // Act
        var latency = new ResponseLatencyStatistics(SessionsOf(messages), TestUsers.AliceAndBob());

        // Assert
        latency.ResultByUserId["u1"].TurnsCount.Should().Be(0);
        latency.ResultByUserId["u2"].TurnsCount.Should().Be(1);
    }

    [Fact]
    public void SessionBoundaryGaps_AreExcluded()
    {
        // A cross-session gap re-opens the dialog rather than answering within it, so it is not credited.

        // Arrange
        var messages = new[]
        {
            Msg(1, "u1", BaseDate),
            Msg(2, "u2", BaseDate.AddDays(1)),
            Msg(3, "u1", BaseDate.AddDays(2)),
        };

        // Act
        var latency = new ResponseLatencyStatistics(SessionsOf(messages), TestUsers.AliceAndBob());

        // Assert
        latency.UsersResults.Sum(result => result.TurnsCount).Should().Be(0);
    }

    [Fact]
    public void ServiceMessages_AreSkippedWithoutBreakingAdjacency()
    {
        // Arrange
        var service = new Message { MessageId = "s1", FromId = string.Empty, Date = BaseDate.AddMinutes(1), Text = string.Empty };
        var messages = new[]
        {
            Msg(1, "u1", BaseDate),
            service,
            Msg(2, "u2", BaseDate.AddMinutes(5)),
        };

        // Act
        var latency = new ResponseLatencyStatistics(SessionsOf(messages), TestUsers.AliceAndBob());

        // The turn pairs u1 → u2 across the service message; the gap is measured from u1's message.

        // Assert
        latency.ResultByUserId["u2"].TurnsCount.Should().Be(1);
    }

    [Fact]
    public void NegativeGaps_AreDropped()
    {
        // Clock skew. DialogSessionStatistics takes its input as ordered, so the skewed order is fed directly.

        // Arrange
        var skewed = new[]
        {
            Msg(1, "u1", BaseDate),
            Msg(2, "u2", BaseDate.AddMinutes(-3)),
        };
        var session = new DialogSession { Index = 0, Start = skewed[0].Date, End = skewed[^1].Date, Messages = skewed };

        // Act
        var latency = new ResponseLatencyStatistics([session], TestUsers.AliceAndBob());

        // Assert
        latency.ResultByUserId["u2"].TurnsCount.Should().Be(0);
    }

    [Fact]
    public void Analysis_AnAnswerWithinTheSecondOfItsCommand_IsTheAnswerersTurn_ThoughHistoryComesNewestFirst()
    {
        // Arrange — u2 answers each of u1's commands within the same second; u1 sends the next one a minute later.
        var messages = new List<Message>();
        var now = BaseDate;
        for (int cycle = 0; cycle < StatisticsConstants.ResponseLatency.MinTurnsForMedian; cycle++)
        {
            messages.Add(new Message { MessageId = $"{(2 * cycle) + 1}", FromId = "u1", Date = now, Text = "/start" });
            messages.Add(new Message { MessageId = $"{(2 * cycle) + 2}", FromId = "u2", Date = now, Text = "Done" });
            now = now.AddMinutes(1);
        }

        messages.Reverse();

        // Act
        var latency = Analyses.PrivateChat("b", "Bot", messages, TestUsers.AliceAndBob()).ResponseLatency;

        // Assert
        var u2 = latency.ResultByUserId["u2"];
        u2.TurnsCount.Should().Be(StatisticsConstants.ResponseLatency.MinTurnsForMedian);
        u2.MedianResponse.Should().Be(TimeSpan.Zero);
        latency.ResultByUserId["u1"].TurnsCount.Should().Be(StatisticsConstants.ResponseLatency.MinTurnsForMedian - 1);
    }

    [Fact]
    public void BelowTurnsFloor_ReportsCountButNullAggregates()
    {
        // Arrange
        var messages = new List<Message>();
        int id = 1;
        var now = BaseDate;
        for (int i = 0; i < StatisticsConstants.ResponseLatency.MinTurnsForMedian - 1; i++)
        {
            messages.Add(Msg(id++, "u1", now));
            now = now.AddMinutes(2);
            messages.Add(Msg(id++, "u2", now));
            now = now.AddMinutes(30);
        }

        var latency = new ResponseLatencyStatistics(SessionsOf([.. messages]), TestUsers.AliceAndBob());

        // Act
        var u2 = latency.ResultByUserId["u2"];

        // Assert
        u2.TurnsCount.Should().Be(StatisticsConstants.ResponseLatency.MinTurnsForMedian - 1);
        u2.MedianResponse.Should().BeNull();
        u2.MeanResponse.Should().BeNull();
        u2.FastestResponse.Should().BeNull();
    }

    [Fact]
    public void Shares_CountAnAnswerOfExactlyTheMarkAsWithinIt()
    {
        // Arrange
        var oneSecond = TimeSpan.FromSeconds(1);
        var answers = new[]
        {
            StatisticsConstants.ResponseLatency.QuickAnswer,
            StatisticsConstants.ResponseLatency.QuickAnswer + oneSecond,
            StatisticsConstants.ResponseLatency.QuarterHourAnswer,
            StatisticsConstants.ResponseLatency.QuarterHourAnswer + oneSecond,
            StatisticsConstants.ResponseLatency.HalfHourAnswer,
            StatisticsConstants.ResponseLatency.HalfHourAnswer + oneSecond,
        };

        // Act
        var u2 = U2AnsweringAfter(answers);

        // Assert
        u2.TurnsCount.Should().Be(6);
        u2.WithinFiveMinutesPercent.Should().BeApproximately(100.0 / 6, 1e-9);
        u2.WithinFifteenMinutesPercent.Should().BeApproximately(100.0 * 3 / 6, 1e-9);
        u2.WithinThirtyMinutesPercent.Should().BeApproximately(100.0 * 5 / 6, 1e-9);
    }

    [Fact]
    public void Percentile90_TakesTheNearestRank()
    {
        // Arrange
        var answers = new[] { 7, 2, 10, 4, 9, 1, 6, 3, 8, 5 }.Select(minutes => TimeSpan.FromMinutes(minutes)).ToArray();

        // Act
        var u2 = U2AnsweringAfter(answers);

        // Assert
        u2.Percentile90Response.Should().Be(TimeSpan.FromMinutes(9));
    }

    [Fact]
    public void Percentile90_OfTheFewestReportedTurns_IsTheSlowest()
    {
        // Arrange
        var answers = Enumerable.Range(1, StatisticsConstants.ResponseLatency.MinTurnsForMedian)
            .Select(minutes => TimeSpan.FromMinutes(minutes))
            .ToArray();

        // Act
        var u2 = U2AnsweringAfter(answers);

        // Assert
        u2.Percentile90Response.Should().Be(answers[^1]);
    }

    [Fact]
    public void BelowTurnsFloor_ReportsNoTail()
    {
        // Arrange
        var answers = Enumerable.Repeat(TimeSpan.FromMinutes(2), StatisticsConstants.ResponseLatency.MinTurnsForMedian - 1).ToArray();

        // Act
        var u2 = U2AnsweringAfter(answers);

        // Assert
        u2.Percentile90Response.Should().BeNull();
        u2.WithinFiveMinutesPercent.Should().BeNull();
        u2.WithinFifteenMinutesPercent.Should().BeNull();
        u2.WithinThirtyMinutesPercent.Should().BeNull();
    }

    [Fact]
    public void Ordering_MedianAscending_TieBreaksByOrdinalId_FlooredUsersLast()
    {
        // Arrange
        var users = new List<User>
        {
            new() { Id = "a3", FirstName = "Slow" },
            new() { Id = "a2", FirstName = "FastTwin2" },
            new() { Id = "a1", FirstName = "FastTwin1" },
            new() { Id = "a0", FirstName = "Silent" },
        };

        // Round-robin turns a3 → a1 → a2 → a3 …: every a1 answer takes 1 minute, a2 1 minute, a3 9 minutes.
        var messages = new List<Message>();
        int id = 1;
        var now = BaseDate;
        for (int cycle = 0; cycle < StatisticsConstants.ResponseLatency.MinTurnsForMedian; cycle++)
        {
            messages.Add(Msg(id++, "a3", now));
            now = now.AddMinutes(1);
            messages.Add(Msg(id++, "a1", now));
            now = now.AddMinutes(1);
            messages.Add(Msg(id++, "a2", now));
            now = now.AddMinutes(9);
        }
        // Close the last cycle so a3 accrues its floor of 9-minute answers.
        messages.Add(Msg(id, "a3", now));

        // Act
        var latency = new ResponseLatencyStatistics(SessionsOf([.. messages]), users);

        // Assert
        latency.UsersResults.Select(result => result.UserId).Should().Equal("a1", "a2", "a3", "a0");
        latency.UsersResults[0].MedianResponse.Should().Be(latency.UsersResults[1].MedianResponse);
        latency.UsersResults[3].MedianResponse.Should().BeNull();
    }

    [Fact]
    public void GroupCorpus_ProducesCompleteDeterministicResults()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(10);
        var first = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var second = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Assert
        first.ResponseLatency.UsersResults.Should().HaveCount(users.Count);
        first.ResponseLatency.ResultByUserId.Keys.Should().BeEquivalentTo(users.Select(user => user.Id));

        foreach (var result in first.ResponseLatency.UsersResults.Where(r => r.MedianResponse is not null))
        {
            result.TurnsCount.Should().BeGreaterThanOrEqualTo(StatisticsConstants.ResponseLatency.MinTurnsForMedian);
            result.FastestResponse.Should().BeLessThanOrEqualTo(result.MedianResponse!.Value);
            result.FastestResponse.Should().BeGreaterThanOrEqualTo(TimeSpan.Zero);
        }

        second.ResponseLatency.UsersResults.Should().Equal(first.ResponseLatency.UsersResults);
    }

    [Fact]
    public void PrivateCorpus_MatchesIndependentRecomputation()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(2, includeServiceMessages: false);
        var stats = Analyses.PrivateChat("p", "Private", messages, users);

        var expected = new Dictionary<string, List<TimeSpan>> { ["g1"] = [], ["g2"] = [] };

        // Act
        foreach (var session in stats.SessionStatistics.Sessions)
        {
            var attributed = session.Messages.Where(m => !string.IsNullOrEmpty(m.FromId)).ToList();
            for (int i = 1; i < attributed.Count; i++)
            {
                if (attributed[i].FromId == attributed[i - 1].FromId)
                    continue;
                var gap = attributed[i].Date - attributed[i - 1].Date;
                if (gap >= TimeSpan.Zero)
                    expected[attributed[i].FromId].Add(gap);
            }
        }

        // Assert
        foreach (var (userId, gaps) in expected)
        {
            var result = stats.ResponseLatency.ResultByUserId[userId];
            result.TurnsCount.Should().Be(gaps.Count);
            if (gaps.Count >= StatisticsConstants.ResponseLatency.MinTurnsForMedian)
            {
                var sorted = gaps.OrderBy(gap => gap).ToList();
                result.FastestResponse.Should().Be(sorted[0]);
                result.MeanResponse.Should().Be(TimeSpan.FromTicks((long)gaps.Average(gap => gap.Ticks)));
            }
        }
    }
}
