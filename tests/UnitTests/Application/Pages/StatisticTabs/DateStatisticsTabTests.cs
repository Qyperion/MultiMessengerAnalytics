using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class DateStatisticsTabTests
{
    private static readonly DateOnly Today = new(2026, 10, 15);

    [Fact]
    public void WeekdayHourTotals_PrivateChat_StackTheOwnerThenThePartner_UpToAll()
    {
        // Arrange — the owner (u2) writes less than the partner, so only the participant order puts them first.
        var (messages, users) = TextConversation.Build(30, 10);
        var stats = new DialogAnalysisResult(
            "p", "Private", messages, users, new StatisticsConfiguration(), DialogKind.Private, participantOrder: ["u2", "u1"]);

        // Act
        var activity = new DateStatisticsProbe(stats).Heatmap;

        // Assert
        activity.Stacks.Select(stack => stack.Name).Should().Equal("User2", "User1");
        ShouldStackUpToAll(activity, stats);
    }

    [Fact]
    public void WeekdayHourTotals_Group_FoldTheTailIntoOthers_UpToAll()
    {
        // Arrange
        var stats = Analyses.Group(14, mentions: true);

        // Act
        var activity = new DateStatisticsProbe(stats).Heatmap;

        // Assert
        activity.Stacks.Should().HaveCount(11);
        activity.Stacks[^1].Name.Should().Be("Others (4)");
        ShouldStackUpToAll(activity, stats);
    }

    [Fact]
    public void WeekdayHourTotals_OfOneMemberPastTheTop_StackThemByName_InAColorOfTheirOwn()
    {
        // Arrange
        var stats = Analyses.Group(GroupPresentationContext.DefaultTopK + 1);

        // Act
        var activity = new DateStatisticsProbe(stats).Heatmap;

        // Assert
        activity.Stacks.Select(stack => stack.Name).Should().BeEquivalentTo(stats.Users.Select(user => user.FullName));
        activity.Stacks.Select(stack => stack.Color).Should().OnlyHaveUniqueItems().And.NotContain(UserColorsPalette.Others);
        ShouldStackUpToAll(activity, stats);
    }

    [Fact]
    public void ActivityByMember_TheOthersRow_SumsMessages_ButLeavesActiveDaysBlank()
    {
        // Arrange
        var stats = Analyses.Group(14, mentions: true);

        // Act
        var breakdown = new DateStatisticsProbe(stats).ByMember;

        // Assert
        var others = breakdown.Rows[^1];
        others.IsOthers.Should().BeTrue();
        breakdown.ColumnTitles[1].Should().Be("Active days");
        others.Cells[1].Should().Be(Placeholder.Missing);
        others.Cells[0].Should().Be(NumberFormat.Integer(breakdown.TailRows.Sum(row => stats.UsersStatistics
            .Single(member => member.User?.Id == row.UserId).CountStatistics.MessagesCount)));
    }

    [Fact]
    public void WeekdayHourCells_ReadDownFromMonday_HourByHour()
    {
        // Arrange — 1 January 2024 is a Monday; the talk starts at 09:00.
        var (messages, users) = TextConversation.Build(30, 10);
        var stats = new DialogAnalysisResult("p", "Private", messages, users, new StatisticsConfiguration(), DialogKind.Private);

        // Act
        var activity = new DateStatisticsProbe(stats).Heatmap;

        // Assert
        activity.Cells.Should().HaveCount(7).And.OnlyContain(hours => hours.Count == 24);
        activity.Cells[0].Sum().Should().Be(messages.Count);
        activity.Cells[0][9].Should().Be(messages.Count(message => message.Date.Hour == 9));
        activity.BusiestCell.Should().Be(activity.Cells[0].Max());
    }

    [Fact]
    public void WeekdayHourActivity_WithoutMessages_HasNothingToDraw()
    {
        // Arrange
        var empty = new DateStatistics(new MessagesCache([]), DayBoundary.Default);

        // Act
        var activity = WeekdayHourActivity.Of(empty, [("Ann", "#111111", empty)], "Others", "#bfbfbf");

        // Assert
        activity.HasMessages.Should().BeFalse();
        activity.Stacks.Should().ContainSingle();
    }

    [Fact]
    public void AllTime_ChatSilentForYears_CallsItsStreakTheLastOne()
    {
        // Arrange
        var stats = BuildPrivate(("u1", Day(2023, 3, 12)), ("u2", Day(2023, 3, 13)), ("u1", Day(2023, 3, 14)));

        // Act
        var tab = new DateStatisticsProbe(stats, ShownPeriod.AllTimeAsOf(Today));

        // Assert
        tab.Streak.Should().Be("Last streak");
        tab.RowNames.Should().Contain(["Last streak", "Last streak start"]).And.NotContain("Current streak");
        tab.Days(tab.All).Should().Be(3);
        tab.Start(tab.All).Should().Be(new DateTime(2023, 3, 12).ToString("d", CultureInfo.CurrentCulture));
    }

    [Theory]
    [InlineData(0, "Current streak")]
    [InlineData(1, "Current streak")]
    [InlineData(2, "Last streak")]
    public void AllTime_StreakStaysCurrent_WhileItsLastDayIsTodayOrYesterday(int daysAgo, string expected)
    {
        // Arrange
        var lastDay = Today.ToDateTime(TimeOnly.MinValue).AddDays(-daysAgo).AddHours(12);
        var stats = BuildPrivate(("u1", lastDay.AddDays(-1)), ("u2", lastDay));

        // Act
        var tab = new DateStatisticsProbe(stats, ShownPeriod.AllTimeAsOf(Today));

        // Assert
        tab.Streak.Should().Be(expected);
        tab.Days(tab.All).Should().Be(2);
    }

    [Fact]
    public void CurrentStreak_IsNone_ForAParticipantWhoseOwnStreakEnded()
    {
        // Arrange — u1 wrote up to yesterday; u2 stopped five days ago.
        var today = Today.ToDateTime(TimeOnly.MinValue).AddHours(12);
        var stats = BuildPrivate(("u2", today.AddDays(-5)), ("u1", today.AddDays(-2)), ("u1", today.AddDays(-1)));

        // Act
        var tab = new DateStatisticsProbe(stats, ShownPeriod.AllTimeAsOf(Today));

        // Assert
        tab.Streak.Should().Be("Current streak");
        tab.Days(tab.Member("u1")).Should().Be(2);
        tab.Days(tab.Member("u2")).Should().Be(0);
        tab.Start(tab.Member("u2")).Should().Be("—");
    }

    [Fact]
    public void EndedPeriod_CallsItsStreakTheLastOne_EvenWhenItRanToTheEnd()
    {
        // Arrange — the streak runs to 31 December, yesterday as seen on 1 January, but the year is over.
        var stats = BuildPrivate(("u1", Day(2025, 12, 30)), ("u2", Day(2025, 12, 31)));

        // Act
        var tab = new DateStatisticsProbe(stats, new ShownPeriod(AnalysisPeriod.OfYear(2025), new DateOnly(2026, 1, 1)));

        // Assert
        tab.Streak.Should().Be("Last streak");
        tab.Days(tab.All).Should().Be(2);
        tab.Days(tab.Member("u1")).Should().Be(1);
    }

    [Fact]
    public void Streak_ReadsFromTheFirstMessageOfItsFirstDay()
    {
        // Arrange — 10–11 March, a day off, then the longer 13–15 March streak.
        var stats = BuildPrivate(
            ("u1", Day(2025, 3, 10)), ("u2", Day(2025, 3, 11)),
            ("u2", Day(2025, 3, 13)), ("u1", Day(2025, 3, 13).AddHours(1)), ("u2", Day(2025, 3, 14)), ("u1", Day(2025, 3, 15)));

        // Act
        var tab = new DateStatisticsProbe(stats);

        // Assert
        tab.Streaks.Select(row => row.Days).Should().Equal(3, 2);
        ShouldRead(tab.Streaks[0].Target, "m3", "Streak of 3 days", Day(2025, 3, 13));
        ShouldRead(tab.Streaks[1].Target, "m1", "Streak of 2 days", Day(2025, 3, 10));
    }

    [Fact]
    public void Silence_ReadsFromTheFirstMessageOfTheDayThatEndedIt()
    {
        // Arrange
        var stats = BuildPrivate(("u1", Day(2025, 3, 10)), ("u2", Day(2025, 3, 14)), ("u1", Day(2025, 3, 14).AddHours(2)));

        // Act
        var tab = new DateStatisticsProbe(stats);

        // Assert
        tab.Silences.Should().ContainSingle().Which.Days.Should().Be(3);
        ShouldRead(tab.Silences[0].Target, "m2", "After 3 days of silence", Day(2025, 3, 14));
    }

    [Fact]
    public void StreaksAndSilences_FindTheirDays_ByTheDayBoundary()
    {
        // Arrange — 02:00 on 13 March still belongs to 12 March under the 04:00 day start.
        var lateNight = new DateTime(2025, 3, 13, 2, 0, 0);
        var stats = BuildPrivate(("u1", Day(2025, 3, 10)), ("u2", lateNight), ("u1", Day(2025, 3, 13)));

        // Act
        var tab = new DateStatisticsProbe(stats);

        // Assert
        ShouldRead(tab.Streaks[0].Target, "m2", "Streak of 2 days", lateNight);
        ShouldRead(tab.Silences[0].Target, "m2", "After 1 day of silence", lateNight);
    }

    [Fact]
    public void FirstAndLastMessageDates_NameTheirDays_ByTheDayBoundary()
    {
        // Arrange — 02:00 on 1 January still belongs to 31 December under the 04:00 day start.
        var stats = BuildPrivate(("u1", Day(2024, 12, 30)), ("u2", new DateTime(2025, 1, 1, 2, 0, 0)));

        // Act
        var tab = new DateStatisticsProbe(stats);

        // Assert
        tab.Cell("First message date", tab.All).Should().Be(new DateTime(2024, 12, 30).ToString("d", CultureInfo.CurrentCulture));
        tab.Cell("Last message date", tab.All).Should().Be(new DateTime(2024, 12, 31).ToString("d", CultureInfo.CurrentCulture));
        tab.Cell("Last message date", tab.Member("u2")).Should().Be(new DateTime(2024, 12, 31).ToString("d", CultureInfo.CurrentCulture));
    }

    [Fact]
    public void Silence_ThatRunsToTheEndOfTheShownDays_HasNoDayAfterToRead()
    {
        // Arrange — a period that runs on for four quiet days after the last message.
        var stats = BuildPrivate(
            window: new TimePeriod(new DateTime(2025, 3, 10), new DateTime(2025, 3, 15)),
            ("u1", Day(2025, 3, 10)), ("u2", Day(2025, 3, 11)));

        // Act
        var tab = new DateStatisticsProbe(stats);

        // Assert
        tab.Silences.Should().ContainSingle().Which.Target.Should().BeNull();
        tab.Streaks.Should().ContainSingle().Which.Target.Should().NotBeNull();
    }

    [Fact]
    public void SilenceRows_ReadADash_ForAColumnWithoutAQuietDay()
    {
        // Arrange — the chat has a message every day, Bob writes on one day, Ann skips 11 March.
        var stats = BuildPrivate(("u1", Day(2025, 3, 10)), ("u2", Day(2025, 3, 11)), ("u1", Day(2025, 3, 12)));
        string[] silenceRows = ["Longest silence", "Longest silence — first day", "Longest silence — last day"];

        // Act
        var tab = new DateStatisticsProbe(stats);

        // Assert
        var quietDay = new DateTime(2025, 3, 11).ToString("d", CultureInfo.CurrentCulture);
        silenceRows.Select(name => tab.Cell(name, tab.All)).Should().Equal("—", "—", "—");
        silenceRows.Select(name => tab.Cell(name, tab.Member("u2"))).Should().Equal("—", "—", "—");
        silenceRows.Select(name => tab.Cell(name, tab.Member("u1"))).Should().Equal("1 day", quietDay, quietDay);
        ParticipantRatio.Format(tab.Row(silenceRows[0]), tab.Member("u1"), tab.Member("u2")).Should().Be("—");
    }

    [Fact]
    public void LongestStreak_HasOneRow()
    {
        // Arrange
        var stats = BuildPrivate(("u1", Day(2025, 3, 10)), ("u2", Day(2025, 3, 11)), ("u1", Day(2025, 3, 13)));

        // Act
        var tab = new DateStatisticsProbe(stats);

        // Assert
        tab.RowNames.Where(name => name.Trim().Length > 0).Should().OnlyHaveUniqueItems();
        tab.Cell("Longest streak", tab.All).Should().Be("2 days");
    }

    [Fact]
    public void StreaksAndSilences_ShowFive_AndTenOnRequest_OnTheTableAndTheTimeline()
    {
        // Arrange — twelve one-day streaks with eleven one-day silences between them.
        var stats = BuildPrivate([.. Enumerable.Range(0, 12).Select(index => ("u1", Day(2025, 3, 1).AddDays(index * 2)))]);
        var tab = new DateStatisticsProbe(stats);

        // Act
        var (fiveStreaks, fiveSilences, fiveBands) = (tab.Streaks.Count, tab.Silences.Count, tab.Bands.Streaks.Count);
        tab.ShowTop(10);

        // Assert
        (fiveStreaks, fiveSilences, fiveBands).Should().Be((5, 5, 5));
        tab.Streaks.Should().HaveCount(10);
        tab.Silences.Should().HaveCount(10);
        tab.Bands.Streaks.Should().Equal(tab.Streaks.Select(row => row.Period));
        tab.Bands.Silences.Should().Equal(tab.Silences.Select(row => row.Period));
    }

    [Fact]
    public void Timeline_CountsEveryMessage_MonthByMonth()
    {
        // Arrange
        var stats = BuildPrivate(("u1", Day(2025, 1, 30)), ("u2", Day(2025, 1, 31)), ("u1", Day(2025, 3, 2)));

        // Act
        var timeline = new DateStatisticsProbe(stats).Bands;

        // Assert
        timeline.Months.Select(month => (month.PeriodStart, (int)month.Value)).Should().Equal(
            (new DateTime(2025, 1, 1), 2), (new DateTime(2025, 2, 1), 0), (new DateTime(2025, 3, 1), 1));
        timeline.From.Should().Be(new DateTime(2025, 1, 1));
        timeline.To.Should().Be(new DateTime(2025, 4, 1));
    }

    [Fact]
    public void TimelineBand_OpensWhatItsTableRowLinksTo()
    {
        // Arrange — a silence that runs to the end of the shown days has nothing to open.
        var stats = BuildPrivate(
            window: new TimePeriod(new DateTime(2025, 3, 10), new DateTime(2025, 3, 15)),
            ("u1", Day(2025, 3, 10)), ("u2", Day(2025, 3, 11)));
        var tab = new DateStatisticsProbe(stats);

        // Act
        tab.Click(new StreakTimelineBand(StreakBandKind.Silence, 0));
        var afterSilence = tab.Context;
        tab.Click(new StreakTimelineBand(StreakBandKind.Streak, 0));

        // Assert
        afterSilence.Should().BeNull();
        tab.Context!.MessageId.Should().Be("m1");
    }

    [Fact]
    public void ContextPanel_ClosesOnANewAnalysis_AndWhenThePageShowsAnotherTab()
    {
        // Arrange
        var stats = BuildPrivate(("u1", Day(2025, 3, 10)), ("u2", Day(2025, 3, 12)));
        var tab = new DateStatisticsProbe(stats);
        var flips = new StatTabFlips();
        tab.PageTabFlips = flips;
        tab.SetParameters();

        // Act
        tab.Show(tab.Silences[0].Target!);
        var opened = tab.Context;
        flips.Notify();
        var afterFlip = tab.Context;

        tab.Show(tab.Streaks[0].Target!);
        tab.Reanalyze(BuildPrivate(("u1", Day(2025, 3, 10)), ("u2", Day(2025, 3, 12))));

        // Assert
        opened!.MessageId.Should().Be("m2");
        afterFlip.Should().BeNull();
        tab.Context.Should().BeNull("another chat or period may not hold the message the panel showed");
    }

    private static void ShouldRead(ConversationTarget? target, string messageId, string heading, DateTime sent)
    {
        target.Should().NotBeNull();
        target!.MessageId.Should().Be(messageId);
        target.Title.Should().Be($"{heading} · {ConversationLabels.Moment(sent)}");
        target.Alignment.Should().Be(ScrollAlignment.Start);
    }

    private static void ShouldStackUpToAll(WeekdayHourActivity activity, DialogAnalysisResult stats)
    {
        var all = stats.WholeDialogStatistics.DateStatistics;
        activity.HourTotals.Should().Equal(all.GroupedByHours.Select(hour => hour.MessagesCount));
        activity.WeekdayTotals.Sum().Should().Be(stats.WholeDialogStatistics.CountStatistics.MessagesCount);
        for (int hour = 0; hour < 24; hour++)
            activity.Stacks.Sum(stack => stack.ByHour[hour]).Should().Be(activity.HourTotals[hour]);
        for (int weekday = 0; weekday < 7; weekday++)
            activity.Stacks.Sum(stack => stack.ByWeekday[weekday]).Should().Be(activity.WeekdayTotals[weekday]);
    }

    private static DateTime Day(int year, int month, int day) => new(year, month, day, 12, 0, 0);

    private static DialogAnalysisResult BuildPrivate(params (string From, DateTime Date)[] messages) =>
        BuildPrivate(window: null, messages);

    private static DialogAnalysisResult BuildPrivate(TimePeriod? window, params (string From, DateTime Date)[] messages)
    {
        var users = new List<User> { new() { Id = "u1", FirstName = "Ann" }, new() { Id = "u2", FirstName = "Bob" } };
        var list = messages
            .Select((message, index) => new Message { MessageId = $"m{index + 1}", FromId = message.From, Date = message.Date, Text = "hello" })
            .ToList();
        return new DialogAnalysisResult("p", "Private", list, users, new StatisticsConfiguration(), DialogKind.Private, window: window);
    }

    private sealed class DateStatisticsProbe : DateStatisticsTabComponent
    {
        public DateStatisticsProbe(DialogAnalysisResult stats, ShownPeriod? shown = null)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
            PageShownPeriod = shown;
        }

        public WeekdayHourActivity Heatmap => WeekdayHourActivity;
        public GroupBreakdown ByMember => DateBreakdown;

        public string Streak => StreakName;
        public IReadOnlyList<string> RowNames => TableStats.Select(stat => stat.StatName).ToList();
        public TableStatItem Row(string name) => TableStats.Single(stat => stat.StatName == name);
        public string Cell(string name, UserMessagesStatistics stats) => Row(name).ValueFunc(stats);
        public UserMessagesStatistics All => AllUsersStatistics;
        public UserMessagesStatistics Member(string id) => Statistics.UsersStatistics.Single(stats => stats.User?.Id == id);
        public int Days(UserMessagesStatistics stats) => StreakDays(stats);
        public string Start(UserMessagesStatistics stats) => StreakStart(stats);

        public IReadOnlyList<PeriodRow> Streaks => TopStreaks;
        public IReadOnlyList<PeriodRow> Silences => TopSilences;
        public StreakTimelineModel Bands => Timeline;
        public void ShowTop(int count) => ShownPeriodsCount = count;
        public void Click(StreakTimelineBand band) => ShowBand(band);

        public ConversationTarget? Context => ContextPanel.Target;
        public void Show(ConversationTarget target) => ContextPanel.Show(target);
        public void SetParameters() => OnParametersSet();

        public void Reanalyze(DialogAnalysisResult stats)
        {
            Statistics = stats;
            OnParametersSet();
        }
    }
}
