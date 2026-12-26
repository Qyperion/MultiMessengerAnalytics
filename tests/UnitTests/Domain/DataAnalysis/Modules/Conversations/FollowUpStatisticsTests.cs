using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Conversations;

public class FollowUpStatisticsTests
{
    private static readonly DayBoundary FourInTheMorning = new(4);
    private static readonly DateTime Noon = new(2024, 3, 12, 12, 0, 0);

    [Fact]
    public void AMessageAnHourAfterTheAuthorsOwn_IsAFollowUp_AndOneSoonerIsNot()
    {
        var statistics = new Chat()
            .Say("u1", Noon)
            .Say("u1", Noon.AddMinutes(59))
            .Say("u2", Noon.AddHours(2))
            .Say("u1", Noon.AddHours(3))
            .Say("u1", Noon.AddHours(4))
            .Analyze();

        var alice = statistics.Of("u1");
        alice.FollowUpsCount.Should().Be(1);
        alice.FollowUpTurnsPercentage.Should().Be(50);
        statistics.Years.Should().ContainSingle().Which.TurnsByUserId["u1"].Should().Be(2);
        statistics.Of("u2").FollowUpsCount.Should().Be(0);
    }

    [Fact]
    public void APauseAcrossTheDayBoundary_IsNoFollowUp_NorAReturnAfterASilence()
    {
        var evening = new DateTime(2024, 3, 12, 22, 0, 0);
        var statistics = new Chat()
            .Say("u1", evening)
            .Say("u1", evening.AddHours(7))
            .Analyze();

        var alice = statistics.Of("u1");
        alice.FollowUpsCount.Should().Be(0);
        alice.RewritesAfterSilenceCount.Should().Be(0);
        statistics.LongestRewrites.Should().BeEmpty();
    }

    [Fact]
    public void TheDayBoundary_DecidesWhetherANightPauseKeepsOneDay()
    {
        var lateEvening = new DateTime(2024, 3, 12, 23, 30, 0);
        var chat = new Chat()
            .Say("u1", lateEvening)
            .Say("u1", lateEvening.AddHours(2));

        chat.Analyze(dayBoundary: FourInTheMorning).Of("u1").FollowUpsCount.Should().Be(1);
        chat.Analyze(dayBoundary: DayBoundary.Midnight).Of("u1").FollowUpsCount.Should().Be(0);
    }

    [Fact]
    public void AMorningPause_PastALateDayBoundary_IsNoFollowUp()
    {
        var early = new DateTime(2024, 3, 12, 5, 0, 0);
        var chat = new Chat()
            .Say("u1", early)
            .Say("u1", early.AddHours(2));

        chat.Analyze(dayBoundary: new DayBoundary(6)).Of("u1").FollowUpsCount.Should().Be(0);
        chat.Analyze(dayBoundary: FourInTheMorning).Of("u1").FollowUpsCount.Should().Be(1);
    }

    [Fact]
    public void ThreeDaysWithoutAMessage_IsAReturn_ButThreeDaysOfTimeAcrossTwoSilentDaysIsNot()
    {
        var statistics = new Chat()
            .Say("u1", Noon)
            .Say("u1", Noon.AddDays(4))
            .Say("u2", Noon.AddDays(5))
            .Say("u2", Noon.AddDays(8).AddHours(11))
            .Analyze();

        var alice = statistics.Of("u1");
        alice.RewritesAfterSilenceCount.Should().Be(1);
        alice.LongestSilenceDays.Should().Be(3);
        alice.FollowUpsCount.Should().Be(0);
        statistics.Of("u2").RewritesAfterSilenceCount.Should().Be(0);
        statistics.LongestRewrites.Should().ContainSingle().Which.UserId.Should().Be("u1");
    }

    [Fact]
    public void AReturnAfterASilenceOfTheChat_CountsItsDays_AsTheDatesCountTheSilence()
    {
        // Arrange — four and a half days of time, three statistics days without a message.
        var morning = new DateTime(2024, 3, 12, 10, 0, 0);
        List<Message> messages =
        [
            new() { MessageId = "1", FromId = "u2", Date = morning.AddHours(-1), Text = "hi" },
            new() { MessageId = "2", FromId = "u1", Date = morning, Text = "anyone?" },
            new() { MessageId = "3", FromId = "u1", Date = morning.AddDays(4).AddHours(13), Text = "back" },
        ];
        var dialog = new DialogAnalysisResult(
            "d", "Dialog", messages, TestUsers.AliceAndBob(), new StatisticsConfiguration(), DialogKind.Private);

        // Act
        var rewrite = dialog.FollowUps.LongestRewrites.Should().ContainSingle().Subject;

        // Assert
        rewrite.SilenceDays.Should().Be(3);
        rewrite.SilenceDays.Should().Be(dialog.WholeDialogStatistics.DateStatistics.MaxPeriodWithoutMessages!.PeriodDuration);
        dialog.FollowUps.Of("u1").LongestSilenceDays.Should().Be(3);
    }

    [Fact]
    public void LongestReturns_GoByTheirDaysWithoutAMessage_BeforeTheirLength()
    {
        // Arrange — the first silence is longer in time, the second holds one more day without a message.
        var start = new DateTime(2024, 3, 12, 5, 0, 0);
        var statistics = new Chat()
            .Say("u1", start)
            .Say("u1", start.AddDays(4).AddHours(21))
            .Say("u2", start.AddDays(8).AddHours(18))
            .Say("u2", start.AddDays(13))
            .Analyze();

        // Act
        var rewrites = statistics.LongestRewrites;

        // Assert
        rewrites.Select(rewrite => rewrite.UserId).Should().Equal("u2", "u1");
        rewrites.Select(rewrite => rewrite.SilenceDays).Should().Equal(4, 3);
    }

    [Fact]
    public void ATurnOfSeveralFollowUps_CountsOnce_AndSetsTheRecord()
    {
        var statistics = new Chat()
            .Say("u1", Noon)
            .Say("u1", Noon.AddHours(1))
            .Say("u1", Noon.AddHours(2))
            .Say("u1", Noon.AddHours(3))
            .Say("u2", Noon.AddHours(4))
            .Say("u1", Noon.AddHours(5))
            .Say("u1", Noon.AddHours(6))
            .Analyze();

        var alice = statistics.Of("u1");
        alice.FollowUpsCount.Should().Be(4);
        alice.MostFollowUpsInTurn.Should().Be(3);
        alice.FollowUpTurnsPercentage.Should().Be(100);
        statistics.Years.Should().ContainSingle().Which.TurnsByUserId["u1"].Should().Be(2);

        var record = statistics.MostFollowUpRuns.Should().ContainSingle().Subject;
        record.Should().Be(new FollowUpRun("u1", Noon, 3, "0"));
    }

    [Fact]
    public void TypicalWait_IsTheMiddlePause_OfAnOddCount()
    {
        var statistics = new Chat()
            .Say("u1", Noon)
            .Say("u1", Noon.AddHours(1))
            .Say("u1", Noon.AddHours(5))
            .Say("u1", Noon.AddHours(7))
            .Analyze();

        statistics.Of("u1").MedianFollowUpGap.Should().Be(TimeSpan.FromHours(2));
    }

    [Fact]
    public void TypicalWait_IsTheMeanOfTheTwoMiddlePauses_OfAnEvenCount()
    {
        var start = new DateTime(2024, 3, 12, 6, 0, 0);
        var statistics = new Chat()
            .Say("u1", start)
            .Say("u1", start.AddHours(1))
            .Say("u1", start.AddHours(3))
            .Say("u1", start.AddHours(6))
            .Say("u1", start.AddHours(11))
            .Analyze();

        statistics.Of("u1").MedianFollowUpGap.Should().Be(TimeSpan.FromHours(2.5));
    }

    [Fact]
    public void TypicalWait_IsUnknown_WithoutAFollowUp()
    {
        var statistics = new Chat()
            .Say("u1", Noon)
            .Say("u2", Noon.AddMinutes(5))
            .Analyze();

        statistics.Of("u1").MedianFollowUpGap.Should().BeNull();
    }

    [Fact]
    public void Years_RunWithoutGaps_AndLeaveAYearOfTooFewTurnsBlank()
    {
        var chat = new Chat();
        AddTurns(chat, new DateTime(2022, 2, 1, 12, 0, 0), StatisticsConstants.FollowUps.MinTurnsPerYear, withFollowUpEvery: 3);
        AddTurns(chat, new DateTime(2024, 2, 1, 12, 0, 0), StatisticsConstants.FollowUps.MinTurnsPerYear - 1, withFollowUpEvery: 1);

        var statistics = chat.Analyze();

        statistics.Years.Select(year => year.Year).Should().Equal(2022, 2023, 2024);
        statistics.Years[0].TurnsWithFollowUpPercentage(["u1"]).Should().BeApproximately(100.0 / 3, 1e-9);
        statistics.Years[1].TurnsWithFollowUpPercentage(["u1"]).Should().BeNull();
        statistics.Years[2].TurnsWithFollowUpPercentage(["u1"]).Should().BeNull();
        statistics.Years[2].TurnsWithFollowUpPercentage(["u1", "u2"]).Should().Be(50);
    }

    [Fact]
    public void ATurn_CountsTowardTheClockYearOfItsFirstMessage()
    {
        var newYearsEve = new DateTime(2023, 12, 31, 23, 0, 0);
        var statistics = new Chat()
            .Say("u1", newYearsEve)
            .Say("u1", newYearsEve.AddHours(2))
            .Say("u2", newYearsEve.AddHours(3))
            .Analyze();

        statistics.Of("u1").FollowUpsCount.Should().Be(1);
        statistics.Years.Select(year => year.Year).Should().Equal(2023, 2024);
        statistics.Years[0].TurnsWithFollowUpByUserId.Should().BeEquivalentTo(new Dictionary<string, int> { ["u1"] = 1 });
        statistics.Years[0].TurnsByUserId.Should().BeEquivalentTo(new Dictionary<string, int> { ["u1"] = 1 });
        statistics.Years[1].TurnsByUserId.Should().BeEquivalentTo(new Dictionary<string, int> { ["u2"] = 1 });
    }

    [Fact]
    public void MostFollowUpRuns_HoldTurnsOfTwoOrMore_TheMostFirst_TheNewerFirstAmongEquals_UpToTheLimit()
    {
        var chat = new Chat();
        var day = new DateTime(2024, 1, 1, 6, 0, 0);
        int[] followUpsPerTurn = [2, 4, 1, 2, 3, 2, 2, 2, 2, 2, 2, 2, 3];
        foreach (int followUps in followUpsPerTurn)
        {
            for (int hour = 0; hour <= followUps; hour++)
                chat.Say("u1", day.AddHours(hour));
            chat.Say("u2", day.AddHours(followUps + 1));
            day = day.AddDays(1);
        }

        var statistics = chat.Analyze();

        var runs = statistics.MostFollowUpRuns;
        runs.Should().HaveCount(StatisticsConstants.FollowUps.TopRunsCount);
        runs.Select(run => run.FollowUpsCount).Should().Equal(4, 3, 3, 2, 2, 2, 2, 2, 2, 2);
        runs[1].Start.Should().BeAfter(runs[2].Start);
        runs.Skip(3).Select(run => run.Start).Should().BeInDescendingOrder();
        runs.Should().OnlyContain(run => run.UserId == "u1");
    }

    [Fact]
    public void AGroup_KeepsMembersWithoutFollowUps_WithZeros()
    {
        var statistics = new Chat()
            .Say("u1", Noon)
            .Say("u1", Noon.AddHours(2))
            .Say("u3", Noon.AddHours(3))
            .Say("u2", Noon.AddHours(4))
            .Analyze(TestUsers.AliceBobCara());

        statistics.UsersResults.Select(result => result.UserId).Should().Equal("u1", "u2", "u3");
        statistics.Of("u1").FollowUpsCount.Should().Be(1);
        statistics.Of("u3").Should().BeEquivalentTo(new
        {
            FollowUpsCount = 0,
            FollowUpTurnsPercentage = 0.0,
            MostFollowUpsInTurn = 0,
            MedianFollowUpGap = (TimeSpan?)null,
            RewritesAfterSilenceCount = 0,
        });
    }

    [Fact]
    public void AnEmptyChat_HasNoYearsNorRecords()
    {
        var statistics = new Chat().Analyze();

        statistics.UsersResults.Should().OnlyContain(result => result.FollowUpsCount == 0);
        statistics.Years.Should().BeEmpty();
        statistics.MostFollowUpRuns.Should().BeEmpty();
        statistics.LongestRewrites.Should().BeEmpty();
    }

    private static void AddTurns(Chat chat, DateTime firstDay, int turns, int withFollowUpEvery)
    {
        for (int turn = 0; turn < turns; turn++)
        {
            var day = firstDay.AddDays(turn);
            chat.Say("u1", day);
            if (turn % withFollowUpEvery == 0)
                chat.Say("u1", day.AddHours(1));
            chat.Say("u2", day.AddHours(2));
        }
    }

    private sealed class Chat
    {
        private readonly List<Message> _messages = [];

        public Chat Say(string userId, DateTime date)
        {
            _messages.Add(new Message
            {
                MessageId = _messages.Count.ToString(CultureInfo.InvariantCulture),
                FromId = userId,
                Date = date,
            });
            return this;
        }

        public FollowUpStatistics Analyze(IReadOnlyCollection<User>? users = null, DayBoundary? dayBoundary = null) =>
            new(_messages, MonologueDetector.DetectRuns(_messages), users ?? TestUsers.AliceAndBob(), dayBoundary ?? FourInTheMorning);
    }
}

file static class FollowUpStatisticsExtensions
{
    extension(FollowUpStatistics statistics)
    {
        public FollowUpUserResult Of(string userId) => statistics.UsersResults.Single(result => result.UserId == userId);
    }
}
