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

public class RhythmStatisticsTests
{
    private static readonly DateTime Morning = new(2024, 3, 12, 8, 0, 0);

    [Fact]
    public void FewerThanTheMinimumOfPausesWithinADay_LeaveNoBurstiness()
    {
        var tooFew = Rhythm(Steps(Morning, StatisticsConstants.Rhythm.MinGaps, TimeSpan.FromMinutes(3)));
        var enough = Rhythm(Steps(Morning, StatisticsConstants.Rhythm.MinGaps + 1, TimeSpan.FromMinutes(3)));

        tooFew.BurstinessWithinDay.Should().BeNull();
        enough.BurstinessWithinDay.Should().NotBeNull();
    }

    [Fact]
    public void AnEvenRhythm_ReadsMinusOne_AndRunsWithQuietStretchesBetweenThem_ReadAsBursts()
    {
        var even = Rhythm(Steps(Morning, 61, TimeSpan.FromMinutes(10)));
        var runs = Rhythm(Enumerable.Range(0, 6)
            .SelectMany(run => Steps(Morning.AddHours(2 * run), 10, TimeSpan.FromMinutes(1))));

        even.BurstinessWithinDay.Should().BeApproximately(-1, 1e-9);
        runs.BurstinessWithinDay.Should().BeGreaterThan(StatisticsConstants.Rhythm.EvenBelow);
    }

    [Fact]
    public void TheNightBetweenTwoDays_StaysOutOfTheBurstinessWithinADay()
    {
        var evening = new DateTime(2024, 3, 12, 19, 0, 0);
        var rhythm = Rhythm([.. Steps(evening, 30, TimeSpan.FromMinutes(5)), .. Steps(evening.AddDays(1), 30, TimeSpan.FromMinutes(5))]);

        rhythm.BurstinessWithinDay.Should().BeApproximately(-1, 1e-9);
        rhythm.DaysWithMessages.Should().Be(2);
    }

    [Fact]
    public void TheDayBoundary_DecidesWhichDayAnEarlyMorningMessageBelongsTo()
    {
        var evening = new DateTime(2024, 3, 12, 20, 0, 0);
        List<DateTime> moments = [.. Steps(evening, 26, TimeSpan.FromMinutes(5)), .. Steps(evening.AddHours(5), 26, TimeSpan.FromMinutes(5))];

        var fourInTheMorning = Rhythm(moments, new DayBoundary(4));
        var midnight = Rhythm(moments, DayBoundary.Midnight);

        fourInTheMorning.DaysWithMessages.Should().Be(1);
        fourInTheMorning.BurstinessWithinDay.Should().BeGreaterThan(-1);
        midnight.DaysWithMessages.Should().Be(2);
        midnight.BurstinessWithinDay.Should().BeApproximately(-1, 1e-9);
    }

    [Fact]
    public void DaysWithMessages_AreAShareOfTheDaysFromTheFirstToTheLast()
    {
        var rhythm = Rhythm([Morning, Morning.AddHours(3), Morning.AddDays(1), Morning.AddDays(9)]);

        rhythm.DaysWithMessages.Should().Be(3);
        rhythm.SpanDays.Should().Be(10);
        rhythm.DaysWithMessagesShare.Should().BeApproximately(0.3, 1e-9);
    }

    [Fact]
    public void ThirtyDaysWithoutAMessage_AreALongBreak_AndTwentyNineAreNot()
    {
        var thirty = Rhythm([Morning, Morning.AddDays(StatisticsConstants.Rhythm.LongBreakDays + 1)]);
        var twentyNine = Rhythm([Morning, Morning.AddDays(StatisticsConstants.Rhythm.LongBreakDays)]);

        thirty.LongBreaksCount.Should().Be(1);
        thirty.LongBreaksDays.Should().Be(30);
        thirty.LongBreaksShare.Should().BeApproximately(30.0 / 32, 1e-9);
        twentyNine.LongBreaksCount.Should().Be(0);
        twentyNine.LongBreaksShare.Should().Be(0);
    }

    [Fact]
    public void SeveralLongBreaks_AddUpTheirSilentDays()
    {
        var rhythm = Rhythm([Morning, Morning.AddDays(40), Morning.AddDays(41), Morning.AddDays(100)]);

        rhythm.LongBreaksCount.Should().Be(2);
        rhythm.LongBreaksDays.Should().Be(39 + 58);
        rhythm.SpanDays.Should().Be(101);
    }

    [Fact]
    public void WithoutAnAuthoredMessage_ThereIsNoSpan_AndNoShares()
    {
        var rhythm = new RhythmStatistics([TestMessages.Service("s1", Morning), TestMessages.Service("s2", Morning.AddDays(40))], DayBoundary.Default);

        rhythm.SpanDays.Should().Be(0);
        rhythm.DaysWithMessages.Should().Be(0);
        rhythm.DaysWithMessagesShare.Should().BeNull();
        rhythm.LongBreaksShare.Should().BeNull();
        rhythm.BurstinessWithinDay.Should().BeNull();
    }

    [Fact]
    public void AMember_GetsTheRhythmOfTheirOwnMessages()
    {
        List<Message> messages =
        [
            TestMessages.Text("1", "u1", Morning),
            TestMessages.Text("2", "u2", Morning.AddHours(1)),
            TestMessages.Text("3", "u1", Morning.AddDays(1)),
            TestMessages.Text("4", "u2", Morning.AddDays(60)),
        ];

        var statistics = Analyses.UsersStatistics(messages, TestUsers.AliceAndBob());
        var whole = statistics[0].Rhythm;
        var alice = statistics.Participants().Single(user => user.MemberId == "u1").Rhythm;
        var bob = statistics.Participants().Single(user => user.MemberId == "u2").Rhythm;

        whole.DaysWithMessages.Should().Be(3);
        whole.SpanDays.Should().Be(61);
        whole.LongBreaksCount.Should().Be(1);
        alice.DaysWithMessages.Should().Be(2);
        alice.SpanDays.Should().Be(2);
        alice.LongBreaksCount.Should().Be(0);
        bob.DaysWithMessages.Should().Be(2);
        bob.SpanDays.Should().Be(61);
        bob.LongBreaksDays.Should().Be(59);
    }

    [Theory]
    [InlineData(-0.2, RhythmBand.FairlyEven)]
    [InlineData(0.44, RhythmBand.FairlyEven)]
    [InlineData(StatisticsConstants.Rhythm.EvenBelow, RhythmBand.Bursts)]
    [InlineData(StatisticsConstants.Rhythm.SharpAbove, RhythmBand.Bursts)]
    [InlineData(0.66, RhythmBand.SharpBursts)]
    public void BandOf_ReadsTheBurstinessWithinADay(double burstiness, RhythmBand band) =>
        RhythmStatistics.BandOf(burstiness).Should().Be(band);

    private static IEnumerable<DateTime> Steps(DateTime start, int count, TimeSpan step) =>
        Enumerable.Range(0, count).Select(index => start + step * index);

    private static RhythmStatistics Rhythm(IEnumerable<DateTime> moments, DayBoundary? dayBoundary = null) =>
        new(
            moments.Select((moment, index) => TestMessages.Text(index.ToString(CultureInfo.InvariantCulture), "u1", moment)).ToList(),
            dayBoundary ?? DayBoundary.Default);
}
