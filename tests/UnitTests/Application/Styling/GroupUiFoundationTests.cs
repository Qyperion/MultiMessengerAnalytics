using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Styling;

public class GroupUiFoundationTests
{
    [Fact]
    public void Palette_HasAtLeastTwelveDistinctColors_StartingWithPrimaryThenSecondary()
    {
        // Act & Assert
        UserColorsPalette.Series.Count.Should().BeGreaterThanOrEqualTo(12);
        UserColorsPalette.Series.Should().OnlyHaveUniqueItems();
        UserColorsPalette.Series[0].Should().Be(UserColorsPalette.Primary);
        UserColorsPalette.Series[1].Should().Be(UserColorsPalette.Secondary);
    }

    // Global chats take the palette from orange on and compare up to five; gold beside orange reads as one color.
    [Fact]
    public void Palette_KeepsGoldOutOfTheFirstFiveChatColors()
    {
        // Arrange
        const string orange = "#fa8c16";
        const string gold = "#faad14";
        var firstFiveChatColors = UserColorsPalette.Series.Skip(GlobalPresentationContext.ScopeColorCount).Take(5).ToList();

        // Act & Assert
        firstFiveChatColors.Should().Contain(orange).And.NotContain(gold);
    }

    [Fact]
    public void TopColorCount_NeverExceedsPalette_AndDefaultTopKStaysWithinIt()
    {
        // Act & Assert
        UserColorsPalette.TopColorCount.Should().BeLessThanOrEqualTo(UserColorsPalette.Series.Count);
        GroupPresentationContext.DefaultTopK.Should().BeLessThanOrEqualTo(UserColorsPalette.TopColorCount);
        StatisticsSettings.MinGroupTopMembers.Should().BeLessThanOrEqualTo(GroupPresentationContext.DefaultTopK);
        StatisticsSettings.MaxGroupTopMembers.Should().BeGreaterThanOrEqualTo(GroupPresentationContext.DefaultTopK);
    }

    // Rows past the palette stay distinct breakdown rows; only their chart series fold onto the neutral.
    [Fact]
    public void MaxTopK_MayExceedTopColorCount()
    {
        // Act & Assert
        StatisticsSettings.MaxGroupTopMembers.Should().BeGreaterThan(UserColorsPalette.TopColorCount);
    }

    [Fact]
    public void ColorAt_IsStableInRange_AndFoldsToOthersPastTheSeries()
    {
        // Act & Assert
        UserColorsPalette.ColorAt(0).Should().Be(UserColorsPalette.Primary);
        UserColorsPalette.ColorAt(1).Should().Be(UserColorsPalette.Secondary);
        UserColorsPalette.ColorAt(UserColorsPalette.Series.Count).Should().Be(UserColorsPalette.Others);
        UserColorsPalette.ColorAt(9999).Should().Be(UserColorsPalette.Others);
    }

    [Fact]
    public void ShownMemberColors_KeepEveryMappedColor_AndGiveTheFoldedOnesOutsideLegendShadesInChartOrder()
    {
        // Arrange
        var map = new Dictionary<string, string>
        {
            ["a"] = UserColorsPalette.Series[2],
            ["b"] = UserColorsPalette.Others,
            ["c"] = UserColorsPalette.Primary,
        };

        // Act
        var colors = UserColorsPalette.ShownMemberColors(map, ["a", "b", "unknown", "c", null]);

        // Assert
        colors.Should().Equal(
            UserColorsPalette.Series[2],
            UserColorsPalette.OutsideLegend[0],
            UserColorsPalette.OutsideLegend[1],
            UserColorsPalette.Primary,
            UserColorsPalette.Others);
    }

    [Fact]
    public void ShownMemberColors_NeverLendsAFoldedMemberALegendHue_AndCyclesTheShadesPastTheLast()
    {
        // Arrange
        var map = Enumerable.Range(0, UserColorsPalette.TopColorCount)
            .ToDictionary(i => $"legend{i}", UserColorsPalette.ColorAt);
        var folded = Enumerable.Range(0, UserColorsPalette.OutsideLegend.Count + 1).Select(i => $"folded{i}").ToList();

        // Act
        var colors = UserColorsPalette.ShownMemberColors(map, [.. map.Keys, .. folded]);

        // Assert
        var foldedColors = colors.Skip(map.Count).ToList();
        colors.Take(map.Count).Should().Equal(map.Values);
        foldedColors.Should().NotIntersectWith(UserColorsPalette.Series);
        foldedColors.Take(UserColorsPalette.OutsideLegend.Count).Should().Equal(UserColorsPalette.OutsideLegend);
        foldedColors[^1].Should().Be(UserColorsPalette.OutsideLegend[0]);
    }

    [Fact]
    public void OutsideLegend_SharesNoColorWithTheSeriesOrTheNeutrals()
    {
        // Act & Assert
        UserColorsPalette.OutsideLegend.Should().OnlyHaveUniqueItems()
            .And.NotIntersectWith(UserColorsPalette.Series)
            .And.NotContain([UserColorsPalette.Aggregate, UserColorsPalette.Others]);
    }

    [Fact]
    public void MemberColor_ReadsTheMap_AndFallsBackToOthersForAnUnmappedOrMissingId()
    {
        // Arrange
        var map = new Dictionary<string, string> { ["a"] = UserColorsPalette.Secondary };

        // Act & Assert
        UserColorsPalette.MemberColor(map, "a").Should().Be(UserColorsPalette.Secondary);
        UserColorsPalette.MemberColor(map, "b").Should().Be(UserColorsPalette.Others);
        UserColorsPalette.MemberColor(map, null).Should().Be(UserColorsPalette.Others);
    }

    [Fact]
    public void MemberColorOrAggregate_ReadsTheMap_AndFallsBackToTheAggregateForAnUnmappedId()
    {
        // Arrange
        var map = new Dictionary<string, string> { ["a"] = UserColorsPalette.Secondary };

        // Act & Assert
        UserColorsPalette.MemberColorOrAggregate(map, "a").Should().Be(UserColorsPalette.Secondary);
        UserColorsPalette.MemberColorOrAggregate(map, "b").Should().Be(UserColorsPalette.Aggregate);
    }

    [Fact]
    public void ColorMap_ForPrivateDialog_IsUnchanged_PrimaryThenSecondaryInDomainOrder()
    {
        // Arrange
        var tab = BuildTab(Analyses.Private());

        var map = tab.Colors();

        // Act
        var realUsers = tab.RealUsers;

        // Assert
        realUsers.Should().HaveCount(2);
        map[realUsers[0].MemberId].Should().Be(UserColorsPalette.Primary);
        map[realUsers[1].MemberId].Should().Be(UserColorsPalette.Secondary);
    }

    [Fact]
    public void ColorMap_ForGroup_GivesBusiestMemberPrimary_DistinctColorsToTopK_AndOthersToTheTail()
    {
        // Arrange
        var tab = BuildTab(Analyses.Group(14));
        var realUsers = tab.RealUsers;

        // Act
        var map = tab.Colors();

        // Assert
        map.Should().HaveCount(realUsers.Count);

        var busiest = realUsers.OrderByDescending(u => u.CountStatistics.MessagesCount).First();
        map[busiest.MemberId].Should().Be(UserColorsPalette.Primary);

        var othersCount = map.Values.Count(color => color == UserColorsPalette.Others);
        othersCount.Should().Be(realUsers.Count - 12);
        map.Values.Where(color => color != UserColorsPalette.Others).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void ColorOfMember_IsTheLegendColor_AndOthersPastTheBudgetOrOutsideTheAnalysis()
    {
        // Arrange
        var tab = BuildTab(Analyses.Group(14));
        var ranked = tab.RealUsers.OrderByDescending(u => u.CountStatistics.MessagesCount).ToList();

        // Act & Assert
        tab.ColorOf(ranked[0].MemberId).Should().Be(UserColorsPalette.Primary);
        tab.ColorOf(ranked[1].MemberId).Should().Be(UserColorsPalette.Secondary);
        tab.ColorOf(ranked[^1].MemberId).Should().Be(UserColorsPalette.Others);
        tab.ColorOf("silent-roster-member").Should().Be(UserColorsPalette.Others);
    }

    [Fact]
    public void ColorOfMember_InAPrivateChat_KeepsTheOwnerBlueAndThePartnerGreen()
    {
        // Arrange
        var tab = BuildTab(Analyses.Private());

        // Act
        var colors = tab.RealUsers.Select(user => tab.ColorOf(user.MemberId));

        // Assert
        colors.Should().Equal(UserColorsPalette.Primary, UserColorsPalette.Secondary);
    }

    [Fact]
    public void BuildBreakdown_RanksDescending_CapsAtTopK_AndFoldsTheTailIntoOthers()
    {
        // Arrange
        var tab = BuildTab(Analyses.Group(14));

        // Act
        var breakdown = tab.Run(
            metric: user => user.CountStatistics.MessagesCount,
            columns: [new BreakdownColumn("Messages", members => members.Sum(m => m.CountStatistics.MessagesCount).ToString(CultureInfo.InvariantCulture))],
            topK: 5);

        // Assert
        breakdown.ColumnTitles.Should().Equal("Messages");
        breakdown.NamedRows.Should().HaveCount(5);
        breakdown.NamedRows.Select(r => r.BarValue).Should().BeInDescendingOrder();
        breakdown.Rows.Select(r => r.Rank).Should().Equal(Enumerable.Range(1, breakdown.Rows.Count));

        var others = breakdown.Rows[^1];
        others.IsOthers.Should().BeTrue();
        others.Name.Should().StartWith("Others");

        var total = tab.RealUsers.Sum(u => (double)u.CountStatistics.MessagesCount);
        breakdown.Rows.Sum(r => r.BarValue).Should().BeApproximately(total, 1e-6);
    }

    [Fact]
    public void BuildBreakdown_DropsNonPositiveMembers_SoAnEmptyMetricYieldsNoRows()
    {
        // Arrange
        var tab = BuildTab(Analyses.Group(6));

        // Act
        var breakdown = tab.Run(
            metric: _ => 0,
            columns: [new BreakdownColumn("Zero", _ => "0")],
            topK: 10);

        // Assert
        breakdown.HasRows.Should().BeFalse();
    }

    private static TestTab BuildTab(DialogAnalysisResult stats) => new(stats);

    private sealed class TestTab : StatisticsTabBase
    {
        public TestTab(DialogAnalysisResult stats) => Statistics = stats;

        public IReadOnlyList<UserMessagesStatistics> RealUsers => UsersStatistics;
        public IReadOnlyDictionary<string, string> Colors() => GetUserColorMap();
        public string ColorOf(string? userId) => ColorOfMember(userId);

        public GroupBreakdown Run(Func<UserMessagesStatistics, double> metric, IReadOnlyList<BreakdownColumn> columns, int topK) =>
            Presentation.BuildBreakdown("test", metric, columns, topK);
    }
}
