using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class RelationshipTrendsTabTests
{
    [Fact]
    public void Group_RiverColors_ShadeTheTopMembersTheLegendFolds_AndKeepTheTailInOthers()
    {
        // Arrange
        const int topK = UserColorsPalette.TopColorCount + 3;
        var stats = Analyses.Group(topK + 2);
        var ranked = stats.UsersStatistics.Where(user => user.User is not null)
            .OrderByDescending(user => user.CountStatistics.MessagesCount).Select(user => user.MemberId).ToList();
        var tab = new TestTab(stats, topK);

        // Act
        var colors = tab.RiverColors;

        // Assert
        ranked.Take(UserColorsPalette.TopColorCount).Select(id => colors[id])
            .Should().Equal(UserColorsPalette.Series.Take(UserColorsPalette.TopColorCount));
        ranked.Skip(UserColorsPalette.TopColorCount).Take(3).Select(id => colors[id])
            .Should().Equal(UserColorsPalette.OutsideLegend.Take(3));
        ranked.Skip(topK).Select(id => colors[id]).Should().OnlyContain(color => color == UserColorsPalette.Others);
    }

    [Fact]
    public void Private_RiverColors_KeepTheOwnerBlueAndThePartnerGreen()
    {
        // Arrange
        var stats = Analyses.Private();
        var tab = new TestTab(stats);

        // Act
        var colors = tab.RiverColors;

        // Assert
        stats.UsersStatistics.Where(user => user.User is not null).Select(user => colors[user.MemberId])
            .Should().Equal(UserColorsPalette.Primary, UserColorsPalette.Secondary);
    }

    [Fact]
    public void ShareSeries_AMonthWithoutMessages_IsAGapInEveryLine_NotAZeroShare()
    {
        // Arrange — messages in January and March only.
        var messages = new List<Message>
        {
            TestMessages.Text("j1", "u1", new DateTime(2024, 1, 5, 10, 0, 0), "hi"),
            TestMessages.Text("j2", "u2", new DateTime(2024, 1, 5, 10, 5, 0), "hi"),
            TestMessages.Text("m1", "u1", new DateTime(2024, 3, 20, 10, 0, 0), "hi"),
            TestMessages.Text("m2", "u1", new DateTime(2024, 3, 20, 10, 5, 0), "hi"),
        };
        var tab = new TestTab(Analyses.PrivateChat("p", "Private", messages, TestUsers.AliceAndBob()));

        // Act
        var balance = tab.BalanceShares;
        var initiative = tab.InitiativeShares;

        // Assert
        balance.Select(series => series.Points.Select(point => point.Value)).Should().BeEquivalentTo(
            new[] { new decimal?[] { 50m, null, 100m }, [50m, null, 0m] }, options => options.WithStrictOrdering());
        initiative.Should().OnlyContain(series => series.Points[1].Value == null);
    }

    [Fact]
    public void ShareStack_FillsEachBandSolidInItsMembersColor()
    {
        // Arrange
        var tab = new TestTab(Analyses.Group(5));

        // Act
        var fill = tab.BalanceOptions.Fill;

        // Assert
        fill.Type.Should().Equal(ApexCharts.FillType.Solid);
        fill.Opacity.Should().Equal(1d);
    }

    [Theory]
    [InlineData(DialogKind.Private, true, "u2", "u1")]
    [InlineData(DialogKind.Group, false, "u1", "u2")]
    public void Stream_FacesOnlyThePairOfAPrivateChatAcrossTheAxis_TheOwnerFirst(DialogKind kind, bool mirrored, params string[] order)
    {
        // Arrange — Alice writes more, Bob owns the chat; of the group Cara wrote nothing.
        List<Message> messages =
        [
            TestMessages.Text("1", "u1", new DateTime(2024, 1, 5, 10, 0, 0)),
            TestMessages.Text("2", "u1", new DateTime(2024, 2, 5, 10, 0, 0)),
            TestMessages.Text("3", "u2", new DateTime(2024, 2, 6, 10, 0, 0)),
        ];
        var users = kind == DialogKind.Group ? TestUsers.AliceBobCara() : TestUsers.AliceAndBob();
        var tab = new TestTab(new DialogAnalysisResult(
            "c", "Chat", messages, users, new StatisticsConfiguration(), kind, participantOrder: kind == DialogKind.Private ? ["u2", "u1"] : null));

        // Act
        var bands = tab.River;

        // Assert
        bands.Select(band => band.EntityId).Should().Equal(order);
        bands.Single(band => band.EntityId == "u1").MonthlyCounts.Should().Equal(
            new Dictionary<DateOnly, int> { [new(2024, 1, 1)] = 1, [new(2024, 2, 1)] = 1 });
        tab.IsRiverMirrored.Should().Be(mirrored);
        tab.Title.Should().Be(mirrored ? "Messages per month, mirrored" : "Messages per month by member");
        tab.Reading.Should().StartWith(mirrored
            ? "Reading: Bob B's messages each month rise above the axis, Alice A's fall below it"
            : "Reading: each member's monthly messages stack on top");
    }

    [Fact]
    public void Stream_OfAPrivateChatWhereOneAloneWrote_IsNotCalledMirrored()
    {
        // Act
        var tab = new TestTab(Analyses.PrivateChat(
            "p", "Private", [TestMessages.Text("1", "u2", new DateTime(2024, 1, 5, 10, 0, 0))], TestUsers.AliceAndBob()));

        // Assert
        tab.River.Should().ContainSingle();
        tab.IsRiverMirrored.Should().BeFalse();
        tab.Title.Should().Be("Messages per month");
    }

    private sealed class TestTab : RelationshipTrendsTabComponent
    {
        public TestTab(DialogAnalysisResult stats, int? groupTopMembers = null)
        {
            Statistics = stats;
            AppState = groupTopMembers is int topMembers
                ? new ScopedAppState { StatisticsSettings = new StatisticsSettings { GroupTopMembers = topMembers } }
                : new ScopedAppState();

            // The tests lay their messages out by month; a chat this small would open on a coarser step.
            SelectedGrouping = TrendPeriodGrouping.Month;
        }

        public IReadOnlyDictionary<string, string> RiverColors => SeriesColorMap;
        public IReadOnlyList<ThemeRiverSeries> River => RiverSeries;
        public bool IsRiverMirrored => MirrorsRiver;
        public string Title => RiverTitle;
        public string Reading => RiverReading;
        public IReadOnlyList<NamedTrendSeries> BalanceShares => BalanceShareSeries;
        public IReadOnlyList<NamedTrendSeries> InitiativeShares => InitiativeShareSeries;
        public ApexCharts.ApexChartOptions<MultiMessengerAnalytics.Application.Charting.TrendChartPoint> BalanceOptions => BalanceShareOptions;
    }
}
