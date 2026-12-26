using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Trends.Eras;

public class EraSeriesBuilderTests
{
    // A Monday.
    private static readonly DateTime FirstMonday = new(2024, 1, 1);

    [Fact]
    public void Weeks_StartOnMonday_OnTheClock_NotAtTheDayStart()
    {
        // Arrange: under the 04:00 day start the Monday 02:00 message counts toward Sunday's day.
        var series = Build(
            Text("u1", FirstMonday.AddDays(6).AddHours(23)),
            Text("u2", FirstMonday.AddDays(7).AddHours(2)));

        // Assert
        series.Select(week => week.Start).Should().Equal(FirstMonday, FirstMonday.AddDays(7));
        series.Select(week => week.Messages).Should().Equal(1, 1);
    }

    [Fact]
    public void WeeksWithoutMessages_StayInTheSeries_AsZeros()
    {
        // Arrange
        var series = Build(Text("u1", FirstMonday.AddHours(10)), Text("u2", FirstMonday.AddDays(21).AddHours(10)));

        // Assert
        series.Should().HaveCount(4);
        series.Select(week => week.Messages).Should().Equal(1, 0, 0, 1);
        series[1].ValueOf(EraDimension.Volume).Should().Be(0);
    }

    [Fact]
    public void AWeekUnderAMeasuresMinimum_LeavesAGap_NotAZero()
    {
        // Arrange: three messages in the first week, five in the second.
        var series = Build(
        [
            .. Conversation(FirstMonday.AddHours(10), 3),
            .. Conversation(FirstMonday.AddDays(7).AddHours(10), 5),
        ]);

        // Assert
        series[0].ValueOf(EraDimension.Volume).Should().Be(3);
        series[0].ValueOf(EraDimension.Balance).Should().BeNull();
        series[0].ValueOf(EraDimension.MessageLength).Should().BeNull();
        series[0].ValueOf(EraDimension.ReplyTime).Should().BeNull();
        series[1].ValueOf(EraDimension.Balance).Should().Be(0.6);
        series[1].ValueOf(EraDimension.MessageLength).Should().Be("hello".Length);
    }

    [Fact]
    public void Answers_AreChangesOfAuthorWithinASession_FromTheLastMessageOfTheRun()
    {
        // Arrange
        var start = FirstMonday.AddHours(10);
        var series = Build(
            Text("u1", start),
            Text("u1", start.AddMinutes(2)),
            Text("u2", start.AddMinutes(5)),
            Text("u2", start.AddMinutes(6)),
            Text("u1", start.AddMinutes(10)),
            Text("u2", start.AddHours(3)),
            Text("u1", start.AddHours(3).AddMinutes(2)));

        // Assert: the reply three hours later opens a new session, so it is no answer.
        series[0].AnswerMinutes.Should().Equal(3, 4, 2);
    }

    [Fact]
    public void Restarts_AreTheInitiativesAfterASilence()
    {
        // Arrange
        var start = FirstMonday.AddHours(8);
        var series = Build(
            Text("u1", start),
            Text("u2", start.AddMinutes(1)),
            Text("u2", start.AddHours(7)),
            Text("u1", start.AddHours(8)));

        // Assert: the first message and the one after seven hours of silence, one of them the first participant's.
        series[0].Restarts.Should().Be(2);
        series[0].FirstParticipantRestarts.Should().Be(1);
    }

    [Fact]
    public void WithoutCoveredDays_TheSeriesRunsFromTheFirstMessagesWeekToTheLastOnes()
    {
        // Arrange
        var eras = Statistics(Text("u1", FirstMonday.AddDays(2)), Text("u2", FirstMonday.AddDays(16)));

        // Act
        var weeks = eras.Analyze(2).Periods;

        // Assert
        weeks.Select(week => week.Start).Should().Equal(FirstMonday, FirstMonday.AddDays(7), FirstMonday.AddDays(14));
    }

    [Fact]
    public void UpToToday_TheSilenceAfterTheLastMessageIsPartOfTheSeries_AndTheRunningWeekIsNot()
    {
        // Arrange: today is a Thursday, five weeks after the last message.
        var eras = Statistics(Text("u1", FirstMonday.AddHours(10)), Text("u2", FirstMonday.AddDays(8)));
        var today = FirstMonday.AddDays(7 * 6 + 3);

        // Act
        var weeks = eras.Analyze(2, new CoveredDays(FirstMonday, today)).Periods;

        // Assert
        weeks.Should().HaveCount(6);
        weeks[^1].Start.Should().Be(FirstMonday.AddDays(7 * 5));
        weeks.Skip(2).Should().OnlyContain(week => week.Messages == 0);
    }

    [Fact]
    public void AFirstWeekBegunPartway_IsLeftOut_LikeTheRunningOne()
    {
        // Arrange: the history begins on a Wednesday.
        var eras = Statistics(Text("u1", FirstMonday.AddDays(2)), Text("u2", FirstMonday.AddDays(9)));

        // Act
        var weeks = eras.Analyze(2, new CoveredDays(FirstMonday.AddDays(2), FirstMonday.AddDays(14))).Periods;

        // Assert
        weeks.Should().ContainSingle().Which.Start.Should().Be(FirstMonday.AddDays(7));
    }

    [Fact]
    public void ASliceOfALongerHistory_CountsItsSilentWeeksBeforeItsFirstMessage()
    {
        // Arrange: the slice covers January, its first message comes in the third week.
        var eras = Statistics(Text("u1", FirstMonday.AddDays(15)), Text("u2", FirstMonday.AddDays(16)));

        // Act
        var weeks = eras.Analyze(2, new CoveredDays(FirstMonday, FirstMonday.AddDays(28))).Periods;

        // Assert
        weeks.Select(week => week.Messages).Should().Equal(0, 0, 2, 0);
    }

    private static List<EraPeriod> Build(params Message[] messages)
    {
        var users = TestUsers.AliceAndBob();
        var configuration = new StatisticsConfiguration();
        var context = DialogAnalysisContext.Build(messages, users, configuration);
        var sessions = new DialogSessionStatistics(context.OrderedMessages, configuration).Sessions;
        return [.. EraSeriesBuilder.Build(context, sessions, "u1")];
    }

    private static EraStatistics Statistics(params Message[] messages) =>
        Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()).Eras;

    private static int _nextId;

    private static Message Text(string from, DateTime date) =>
        TestMessages.Text(Interlocked.Increment(ref _nextId).ToString(CultureInfo.InvariantCulture), from, date);

    // Authors alternate, the first participant first, a minute apart.
    private static IEnumerable<Message> Conversation(DateTime start, int messages) =>
        Enumerable.Range(0, messages).Select(index => Text(index % 2 == 0 ? "u1" : "u2", start.AddMinutes(index)));
}
