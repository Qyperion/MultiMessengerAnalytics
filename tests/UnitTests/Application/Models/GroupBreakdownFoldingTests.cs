using AwesomeAssertions;
using AwesomeAssertions.Execution;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

// A group of 50 yields more than TopK contributors for every metric, so each test exercises the fold.
public sealed class GroupBreakdownFoldingTests
{
    // A circuit with default settings gives the tabs DefaultTopK.
    private const int TopK = GroupPresentationContext.DefaultTopK;

    private static readonly DialogAnalysisResult Group = Analyses.Group(50, serviceMessages: true);

    [Fact]
    public void BuildBreakdown_RanksTopKByMetric_FoldsTailIntoOthers_AndKeepsExpandableTail()
    {
        // Arrange
        var context = new GroupPresentationContext(Group);
        IReadOnlyList<BreakdownColumn> columns =
        [
            new("Messages", m => NumberFormat.Integer(m.Sum(u => u.CountStatistics.MessagesCount))),
            new("Single", m => m.Count == 1 ? "one" : "—"),
        ];

        var breakdown = context.BuildBreakdown("pin", user => user.CountStatistics.MessagesCount, columns, TopK);

        // OrderByDescending is stable, so ties keep source order, as BuildBreakdown does.
        var expected = Group.UsersStatistics
            .Where(user => user.User is not null && user.CountStatistics.MessagesCount > 0)
            .OrderByDescending(user => user.CountStatistics.MessagesCount)
            .ToList();

        // Act
        using var _ = new AssertionScope();

        // Assert
        expected.Count.Should().BeGreaterThan(TopK, "the fixture must fold a tail for the pin to cover Others");

        breakdown.ColumnTitles.Should().Equal("Messages", "Single");
        breakdown.NamedRows.Should().HaveCount(TopK);

        for (int i = 0; i < TopK; i++)
        {
            breakdown.Rows[i].Rank.Should().Be(i + 1);
            breakdown.Rows[i].IsOthers.Should().BeFalse();
            breakdown.Rows[i].UserId.Should().Be(expected[i].MemberId);
            breakdown.Rows[i].BarValue.Should().Be(expected[i].CountStatistics.MessagesCount);
            breakdown.Rows[i].Cells[0].Should().Be(NumberFormat.Integer(expected[i].CountStatistics.MessagesCount));
            breakdown.Rows[i].Cells[1].Should().Be("one");
        }

        var tail = expected.Skip(TopK).ToList();
        var othersRow = breakdown.Rows[TopK];
        othersRow.IsOthers.Should().BeTrue();
        othersRow.Rank.Should().Be(TopK + 1);
        othersRow.Name.Should().Be($"Others ({tail.Count})");
        othersRow.UserId.Should().BeNull();
        othersRow.BarValue.Should().Be(tail.Sum(user => user.CountStatistics.MessagesCount));
        othersRow.Cells[0].Should().Be(NumberFormat.Integer(tail.Sum(user => user.CountStatistics.MessagesCount)));
        othersRow.Cells[1].Should().Be("—");

        breakdown.TailRows.Should().HaveCount(tail.Count);
        for (int i = 0; i < tail.Count; i++)
        {
            breakdown.TailRows[i].Rank.Should().Be(TopK + 1 + i);
            breakdown.TailRows[i].IsOthers.Should().BeFalse();
            breakdown.TailRows[i].UserId.Should().Be(tail[i].MemberId);
            breakdown.TailRows[i].Cells[1].Should().Be("one");
        }
    }

    [Fact]
    public void BuildBreakdown_GivesATailOfOneARowOfItsOwn_AndFoldsATailOfTwo()
    {
        // Arrange
        var context = new GroupPresentationContext(Group);
        IReadOnlyList<BreakdownColumn> columns = [new("Messages", m => NumberFormat.Integer(m.Sum(u => u.CountStatistics.MessagesCount)))];
        int ranked = Group.ParticipantsStatistics.Count(user => user.CountStatistics.MessagesCount > 0);

        // Act
        var tailOfOne = context.BuildBreakdown("tail-of-one", user => user.CountStatistics.MessagesCount, columns, ranked - 1);
        var tailOfTwo = context.BuildBreakdown("tail-of-two", user => user.CountStatistics.MessagesCount, columns, ranked - 2);

        // Assert
        using var _ = new AssertionScope();
        tailOfOne.Rows.Should().HaveCount(ranked).And.OnlyContain(row => !row.IsOthers);
        tailOfOne.Rows[^1].Rank.Should().Be(ranked);
        tailOfOne.TailRows.Should().BeEmpty();
        tailOfTwo.Rows[^1].Name.Should().Be("Others (2)");
        tailOfTwo.TailRows.Should().HaveCount(2);
    }

    [Fact]
    public void FoldsMembers_TellsBeforehandWhetherTheBreakdownHasAnOthersRow()
    {
        // Arrange
        var context = new GroupPresentationContext(Group);
        IReadOnlyList<BreakdownColumn> columns = [new("Messages", m => NumberFormat.Integer(m.Sum(u => u.CountStatistics.MessagesCount)))];
        int ranked = Group.ParticipantsStatistics.Count(user => user.CountStatistics.MessagesCount > 0);
        static double Messages(UserMessagesStatistics user) => user.CountStatistics.MessagesCount;

        // Act
        var tailOfOne = context.BuildBreakdown("folds-one", Messages, columns, ranked - 1);
        var tailOfTwo = context.BuildBreakdown("folds-two", Messages, columns, ranked - 2);

        // Assert
        using var _ = new AssertionScope();
        context.FoldsMembers(Messages, ranked - 1).Should().BeFalse();
        tailOfOne.HasOthers.Should().BeFalse();
        context.FoldsMembers(Messages, ranked - 2).Should().BeTrue();
        tailOfTwo.HasOthers.Should().BeTrue();
    }

    [Fact]
    public void OpenerBreakdown_RanksByDaysOpenedThenClosed_AndAggregatesOthersOverTotalDays()
    {
        // Arrange
        var probe = new DailyOpenerProbe();
        probe.Init(Group);
        var breakdown = probe.Breakdown;
        int totalDays = probe.TotalDaysValue;

        var expected = Group.DailyOpenerStatistics.UsersResults
            .Where(result => result.DaysOpened > 0 || result.DaysClosed > 0)
            .OrderByDescending(result => result.DaysOpened)
            .ThenByDescending(result => result.DaysClosed)
            .ToList();

        // Act
        using var _ = new AssertionScope();

        // Assert
        expected.Count.Should().BeGreaterThan(TopK, "the fixture must fold a tail for the pin to cover Others");

        breakdown.ColumnTitles.Should().Equal("Days opened", "Open %", "Days closed", "Close %");
        breakdown.NamedRows.Should().HaveCount(TopK);

        for (int i = 0; i < TopK; i++)
        {
            breakdown.Rows[i].Rank.Should().Be(i + 1);
            breakdown.Rows[i].IsOthers.Should().BeFalse();
            breakdown.Rows[i].UserId.Should().Be(expected[i].UserId);
            breakdown.Rows[i].BarValue.Should().Be(expected[i].DaysOpened);
            breakdown.Rows[i].Cells[0].Should().Be(NumberFormat.Integer(expected[i].DaysOpened));
        }

        var tail = expected.Skip(TopK).ToList();
        int openedSum = tail.Sum(result => result.DaysOpened);
        int closedSum = tail.Sum(result => result.DaysClosed);
        var othersRow = breakdown.Rows[TopK];
        othersRow.IsOthers.Should().BeTrue();
        othersRow.Rank.Should().Be(TopK + 1);
        othersRow.Name.Should().Be($"Others ({tail.Count})");
        othersRow.BarValue.Should().Be(openedSum);
        // Others percentages are a share of the whole timeline's days, not a sum of the members' per-user percentages.
        othersRow.Cells[0].Should().Be(NumberFormat.Integer(openedSum));
        othersRow.Cells[1].Should().Be(FormatPercentOfDays(openedSum, totalDays));
        othersRow.Cells[2].Should().Be(NumberFormat.Integer(closedSum));
        othersRow.Cells[3].Should().Be(FormatPercentOfDays(closedSum, totalDays));

        breakdown.TailRows.Should().HaveCount(tail.Count);
        for (int i = 0; i < tail.Count; i++)
        {
            breakdown.TailRows[i].Rank.Should().Be(TopK + 1 + i);
            breakdown.TailRows[i].UserId.Should().Be(tail[i].UserId);
        }
    }

    [Fact]
    public void MonologueBreakdown_RanksByCountThenLongest_AndFoldsOthersWithWeightedAverage()
    {
        // Arrange
        var probe = new MonologueProbe();
        probe.Init(Group);
        var breakdown = probe.Breakdown;

        var expected = Group.MonologueStatistics.UsersResults
            .Where(result => result.MonologuesCount > 0)
            .OrderByDescending(result => result.MonologuesCount)
            .ThenByDescending(result => result.LongestMonologueLength)
            .ToList();

        // Act
        using var _ = new AssertionScope();

        // Assert
        expected.Count.Should().BeGreaterThan(TopK, "the fixture must fold a tail for the pin to cover Others");

        breakdown.ColumnTitles.Should().Equal("Monologues", "Longest", "Average", "In monologues %");
        breakdown.NamedRows.Should().HaveCount(TopK);

        for (int i = 0; i < TopK; i++)
        {
            breakdown.Rows[i].Rank.Should().Be(i + 1);
            breakdown.Rows[i].IsOthers.Should().BeFalse();
            breakdown.Rows[i].UserId.Should().Be(expected[i].UserId);
            breakdown.Rows[i].BarValue.Should().Be(expected[i].MonologuesCount);
        }

        var tail = expected.Skip(TopK).ToList();
        int countSum = tail.Sum(result => result.MonologuesCount);
        int longest = tail.Max(result => result.LongestMonologueLength);
        double weightedAverage = countSum > 0
            ? tail.Sum(result => result.AverageMonologueLength * result.MonologuesCount) / countSum
            : 0;
        var othersRow = breakdown.Rows[TopK];
        othersRow.IsOthers.Should().BeTrue();
        othersRow.Rank.Should().Be(TopK + 1);
        othersRow.Name.Should().Be($"Others ({tail.Count})");
        othersRow.BarValue.Should().Be(countSum);
        othersRow.Cells[0].Should().Be(NumberFormat.Integer(countSum));
        othersRow.Cells[1].Should().Be(NumberFormat.Integer(longest));
        // The tail's average is weighted by each member's monologue count, not a mean of per-user means.
        othersRow.Cells[2].Should().Be(NumberFormat.Average(weightedAverage));
        othersRow.Cells[3].Should().Be("—");

        breakdown.TailRows.Should().HaveCount(tail.Count);
        for (int i = 0; i < tail.Count; i++)
        {
            breakdown.TailRows[i].Rank.Should().Be(TopK + 1 + i);
            breakdown.TailRows[i].UserId.Should().Be(tail[i].UserId);
        }
    }

    private static string FormatPercentOfDays(int days, int totalDays) =>
        NumberFormat.Percent(totalDays > 0 ? (double)days / totalDays : 0);

    private sealed class DailyOpenerProbe : DailyOpenerTabComponent
    {
        public DailyOpenerProbe() => AppState = new ScopedAppState();

        public GroupBreakdown Breakdown => OpenerBreakdown;
        public int TotalDaysValue => TotalDays;

        public void Init(DialogAnalysisResult statistics)
        {
            Statistics = statistics;
            OnParametersSet();
        }
    }

    private sealed class MonologueProbe : MonologueTabComponent
    {
        public MonologueProbe() => AppState = new ScopedAppState();

        public GroupBreakdown Breakdown => MonologueBreakdown;

        public void Init(DialogAnalysisResult statistics)
        {
            Statistics = statistics;
            OnParametersSet();
        }
    }
}
