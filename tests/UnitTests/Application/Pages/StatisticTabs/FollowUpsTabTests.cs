using ApexCharts;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class FollowUpsTabTests
{
    private const int AlicesTurns = 1201;

    [Fact]
    public void YearShare_KeepsAShareUnderATenth_AndWritesItAsBelowATenth()
    {
        // Arrange — one of Alice's turns that year holds a follow-up, under a tenth of a percent of them.
        var tab = new TestTab(Analyses.PrivateChat("p", "Private", OneFollowUpAmongManyTurns(), TestUsers.AliceAndBob()));

        // Act
        var shares = tab.GetYearShareChart().Series.Select(series => series.Points.Single().Share).ToList();
        var options = tab.GetYearShareOptions();

        // Assert
        shares.Should().HaveCount(2).And.Contain(0);
        shares.Should().ContainSingle(share => share > 0).Which.Should().BeApproximately(100.0 / AlicesTurns, 1e-9);
        options.DataLabels.Formatter.Should().Contain("regionalFormat.numberFloored(val, 1) + '%'");
        options.Tooltip.Y.Formatter.Should().Contain("regionalFormat.numberUpToFloored(val, 1) + '%'");
    }

    [Fact]
    public void RewriteRow_IsSilentFromTheFirstDayWithoutAMessage()
    {
        // Arrange — the last message before the silence, at 02:00 on 11 March, still belongs to 10 March.
        var tab = new TestTab(Analyses.PrivateChat("p", "Private",
        [
            TestMessages.Text("1", "u1", new DateTime(2024, 3, 10, 12, 0, 0)),
            TestMessages.Text("2", "u2", new DateTime(2024, 3, 10, 12, 5, 0)),
            TestMessages.Text("3", "u1", new DateTime(2024, 3, 11, 2, 0, 0)),
            TestMessages.Text("4", "u1", new DateTime(2024, 3, 16, 9, 0, 0)),
        ], TestUsers.AliceAndBob()));

        // Act
        var row = tab.GetRewriteRows().Should().ContainSingle().Subject;

        // Assert
        row.SilentSince.Should().Be(DateFormat.Day(new DateTime(2024, 3, 11)));
        row.WroteAgain.Should().Be(DateFormat.Day(new DateTime(2024, 3, 16)));
        row.Days.Should().Be(5);
    }

    private static List<Message> OneFollowUpAmongManyTurns()
    {
        var start = new DateTime(2024, 3, 12, 8, 0, 0);
        var messages = new List<Message>();
        for (int turn = 0; turn < AlicesTurns - 1; turn++)
        {
            messages.Add(TestMessages.Text($"a{turn}", "u1", start.AddSeconds(turn * 20)));
            messages.Add(TestMessages.Text($"b{turn}", "u2", start.AddSeconds(turn * 20 + 10)));
        }

        messages.Add(TestMessages.Text("last", "u1", start.AddHours(8)));
        messages.Add(TestMessages.Text("follow-up", "u1", start.AddHours(9.5)));
        return messages;
    }

    private sealed class TestTab : FollowUpsTabComponent
    {
        public TestTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public MemberShareChart GetYearShareChart() => YearShareChart;

        public IReadOnlyList<RewriteRow> GetRewriteRows() => RewriteRows;

        public ApexChartOptions<MemberSharePoint> GetYearShareOptions() => YearShareOptions;
    }
}
