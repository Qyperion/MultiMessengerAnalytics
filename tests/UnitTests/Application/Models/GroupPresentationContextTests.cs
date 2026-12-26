using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class GroupPresentationContextTests
{
    [Fact]
    public void RankedMembers_OrdersByMessagesDescending_WithSequentialRanks()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 8);

        // Act
        var members = context.RankedMembers("rank-order", member => member);

        // Assert
        members.Select(m => m.Messages).Should().BeInDescendingOrder();
        members.Select(m => m.Rank).Should().Equal(Enumerable.Range(1, members.Count));
        members.Should().OnlyContain(m => m.Name.Length > 0);
    }

    [Fact]
    public void RankedMembers_SharesSumToOne_EvenAmongServiceMessages()
    {
        // Arrange
        var context = new GroupPresentationContext(Analyses.Group(8, serviceMessages: true));

        // Act
        var shares = context.RankedMembers("share-sum", member => member.Share);

        // Assert
        shares.Sum().Should().BeApproximately(1.0, 1e-9);
    }

    [Fact]
    public void BuildBreakdown_CapsAtTopK_AndFoldsTheTailIntoOthers()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 14);

        // Act
        var breakdown = context.BuildBreakdown(
            "fold",
            user => user.CountStatistics.MessagesCount,
            [new BreakdownColumn("Messages", members => members.Sum(m => m.CountStatistics.MessagesCount).ToString(CultureInfo.InvariantCulture))],
            topK: 5);

        // Assert
        breakdown.NamedRows.Should().HaveCount(5);
        breakdown.NamedRows.Select(r => r.BarValue).Should().BeInDescendingOrder();

        var others = breakdown.Rows[^1];
        others.IsOthers.Should().BeTrue();
        others.Name.Should().Be($"Others ({context.UsersStatistics.Count - 5})");

        var total = context.UsersStatistics.Sum(u => (double)u.CountStatistics.MessagesCount);
        breakdown.Rows.Sum(r => r.BarValue).Should().BeApproximately(total, 1e-6);
    }

    [Fact]
    public void BuildBreakdown_ProjectsTail_IntoRowsWithContinuingRanks_AndPerMemberCells()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 14);

        var breakdown = context.BuildBreakdown(
            "tail-rows",
            user => user.CountStatistics.MessagesCount,
            [new BreakdownColumn("Messages", members => members.Sum(m => m.CountStatistics.MessagesCount).ToString(CultureInfo.InvariantCulture))],
            topK: 5);

        // Act
        var tailCount = context.UsersStatistics.Count - 5;

        // Assert
        breakdown.TailRows.Should().HaveCount(tailCount);

        breakdown.TailRows.Select(r => r.Rank).Should().Equal(Enumerable.Range(6, tailCount));

        breakdown.TailRows.Select(r => r.BarValue).Should().BeInDescendingOrder();
        breakdown.TailRows.Should().OnlyContain(r => !r.IsOthers && r.Cells.Count == breakdown.ColumnTitles.Count);
        breakdown.TailRows.Should().OnlyContain(r => !string.IsNullOrWhiteSpace(r.Name));

        var othersMessages = int.Parse(breakdown.Rows[^1].Cells[0], CultureInfo.InvariantCulture);
        breakdown.TailRows.Sum(r => int.Parse(r.Cells[0], CultureInfo.InvariantCulture)).Should().Be(othersMessages);
    }

    [Fact]
    public void BuildBreakdown_GivesEachMemberRowItsColumnsSortValues_AndTheOthersRowAPlaceForEach()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 14);

        // Act
        var breakdown = context.BuildBreakdown(
            "sort-values",
            user => user.CountStatistics.MessagesCount,
            [
                BreakdownColumn.Sum("Messages", user => user.CountStatistics.MessagesCount),
                new BreakdownColumn("Label", members => "x"),
            ],
            topK: 5);

        // Assert
        breakdown.NamedRows.Concat(breakdown.TailRows).Should().OnlyContain(row =>
            row.SortValues.Count == 2 && row.SortValues[0] == row.BarValue && row.SortValues[1] == null);
        breakdown.Rows[^1].IsOthers.Should().BeTrue();
        breakdown.Rows[^1].SortValues.Should().HaveCount(2).And.OnlyContain(value => value == null);
        breakdown.IsSortable(0).Should().BeTrue();
        breakdown.IsSortable(1).Should().BeFalse();
    }

    [Fact]
    public void BuildBreakdown_WithoutTail_HasEmptyTailRows()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 6);

        // Act
        var breakdown = context.BuildBreakdown(
            "no-tail",
            user => user.CountStatistics.MessagesCount,
            [new BreakdownColumn("Messages", members => members.Sum(m => m.CountStatistics.MessagesCount).ToString(CultureInfo.InvariantCulture))],
            topK: 10);

        // Assert
        breakdown.Rows.Should().NotContain(r => r.IsOthers);
        breakdown.TailRows.Should().BeEmpty();
    }

    [Fact]
    public void BuildBreakdown_ForPrivateDialog_HasNoOthers_NorTail()
    {
        // Arrange
        var context = BuildPrivateContext();

        // Act
        var breakdown = context.BuildBreakdown(
            "private-no-tail",
            user => user.CountStatistics.MessagesCount,
            [new BreakdownColumn("Messages", members => members.Sum(m => m.CountStatistics.MessagesCount).ToString(CultureInfo.InvariantCulture))]);

        // Assert
        breakdown.Rows.Should().NotContain(r => r.IsOthers);
        breakdown.TailRows.Should().BeEmpty();
    }

    [Fact]
    public void BuildBreakdown_DropsNonPositiveMembers()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 6);

        // Act
        var breakdown = context.BuildBreakdown(
            "non-positive",
            _ => 0,
            [new BreakdownColumn("Zero", _ => "0")],
            topK: 10);

        // Assert
        breakdown.HasRows.Should().BeFalse();
    }

    [Fact]
    public void BuildBreakdown_AColumnEveryMemberFormatsToThePlaceholder_IsBlank()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 8);

        // Act
        var breakdown = context.BuildBreakdown(
            "placeholder-blank",
            user => user.CountStatistics.MessagesCount,
            [MessagesColumn, new BreakdownColumn("Nothing", _ => BreakdownColumn.BlankCell)],
            topK: 3);

        // Assert
        breakdown.BlankColumns.Should().BeEquivalentTo([1]);
        breakdown.ShownColumns.Should().Equal(0);
        breakdown.ColumnTitles.Should().HaveCount(2);
    }

    [Fact]
    public void BuildBreakdown_AColumnWhosePredicateHoldsForEveryMember_IsBlank()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 8);

        // Act
        var breakdown = context.BuildBreakdown(
            "predicate-blank",
            user => user.CountStatistics.MessagesCount,
            [new BreakdownColumn("Zero", _ => "0", IsBlank: _ => true), MessagesColumn],
            topK: 3);

        // Assert
        breakdown.ShownColumns.Should().Equal(1);
    }

    [Fact]
    public void BuildBreakdown_AColumnWithAValueOnlyInTheTail_IsKept()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 8);
        var last = context.UsersStatistics[0];
        var lastId = last.MemberId;

        // Act
        var breakdown = context.BuildBreakdown(
            "tail-value",
            user => user == last ? 1 : 10,
            [new BreakdownColumn("Rare", members => members.Contains(last) ? "1" : "0", IsBlank: user => user != last)],
            topK: 3);

        // Assert
        breakdown.TailRows.Should().Contain(row => row.UserId == lastId);
        breakdown.BlankColumns.Should().BeEmpty();
    }

    [Fact]
    public void BuildBreakdown_APlaceholderOnlyOnTheOthersRow_KeepsTheColumn()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 8);

        // Act
        var breakdown = context.BuildBreakdown(
            "others-placeholder",
            user => user.CountStatistics.MessagesCount,
            [new BreakdownColumn("Per member", members => members.Count == 1 ? "1" : BreakdownColumn.BlankCell)],
            topK: 3);

        // Assert
        breakdown.Rows[^1].Cells.Should().Equal(BreakdownColumn.BlankCell);
        breakdown.BlankColumns.Should().BeEmpty();
    }

    [Fact]
    public void BuildBreakdown_APerMemberCount_ShowsADashOnTheOthersRow_AndSortsEachMemberByItsCount()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 8);

        // Act
        var breakdown = context.BuildBreakdown(
            "per-member-count",
            user => user.CountStatistics.MessagesCount,
            [BreakdownColumn.PerMemberCount("Active days", user => user.DateStatistics.DaysWithMessages)],
            topK: 3);

        // Assert
        breakdown.Rows[^1].IsOthers.Should().BeTrue();
        breakdown.Rows[^1].Cells.Should().Equal(BreakdownColumn.BlankCell);
        breakdown.NamedRows.Concat(breakdown.TailRows).Should().OnlyContain(row =>
            row.Cells[0] == NumberFormat.Integer(context.GetUserStatistics(row.UserId).DateStatistics.DaysWithMessages)
            && row.SortValues[0] == context.GetUserStatistics(row.UserId).DateStatistics.DaysWithMessages);
        breakdown.IsSortable(0).Should().BeTrue();
    }

    [Fact]
    public void BuildBreakdown_CarriesEachColumnsHint_AlignedToItsTitle()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 8);

        // Act
        var breakdown = context.BuildBreakdown(
            "hints",
            user => user.CountStatistics.MessagesCount,
            [MessagesColumn, new BreakdownColumn("Share", _ => "1%", Hint: "Of the member's own messages.")],
            topK: 3);

        // Assert
        breakdown.ColumnHintAt(0).Should().BeNull();
        breakdown.ColumnHintAt(1).Should().Be("Of the member's own messages.");
    }

    [Fact]
    public void TailUserIds_IsEmptyForPrivateDialog()
    {
        // Arrange & Act
        var context = BuildPrivateContext();

        // Assert
        context.TailUserIds().Should().BeEmpty();
        context.SeriesMembers().Should().HaveCount(2);
    }

    [Theory]
    [InlineData(5, 5, 0)]
    [InlineData(6, 6, 0)]
    [InlineData(7, 5, 2)]
    [InlineData(14, 5, 9)]
    public void SeriesMembersAndTheTail_AreTheWholeGroup_AndATailOfOneIsDrawnByName(int userCount, int drawn, int folded)
    {
        // Arrange
        var context = BuildGroupContext(userCount);

        // Act
        var members = context.SeriesMembers(topK: 5);
        var tail = context.TailUserIds(topK: 5);

        // Assert
        members.Should().HaveCount(drawn);
        tail.Should().HaveCount(folded);
        members.Select(GroupPresentationContext.ResolveMemberId).Concat(tail)
            .Should().BeEquivalentTo(context.UsersStatistics.Select(GroupPresentationContext.ResolveMemberId));
        members.Select(member => member.CountStatistics.MessagesCount).Should().BeInDescendingOrder();
    }

    [Fact]
    public void UserColorMap_ForPrivateDialog_KeepsDomainOrder_PrimaryThenSecondary()
    {
        // Arrange
        var context = BuildPrivateContext();

        var map = context.UserColorMap;

        // Act
        var realUsers = context.UsersStatistics;

        // Assert
        realUsers.Should().HaveCount(2);
        map[realUsers[0].MemberId].Should().Be(UserColorsPalette.Primary);
        map[realUsers[1].MemberId].Should().Be(UserColorsPalette.Secondary);
    }

    [Fact]
    public void UserColorMap_ForGroup_RanksByMessages_AndFoldsPastTopColorCount()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 14);
        var realUsers = context.UsersStatistics;

        // Act
        var map = context.UserColorMap;

        // Assert
        map.Should().HaveCount(realUsers.Count);

        var busiest = realUsers.OrderByDescending(u => u.CountStatistics.MessagesCount).First();
        map[busiest.MemberId].Should().Be(UserColorsPalette.Primary);

        var othersCount = map.Values.Count(color => color == UserColorsPalette.Others);
        othersCount.Should().Be(realUsers.Count - UserColorsPalette.TopColorCount);
        map.Values.Where(color => color != UserColorsPalette.Others).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void SelectGroupSeries_PutsTheNeutralAggregateFirst_ThenTheTopKBusiestFirst_AndDropsTheTail()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 8);
        var topIds = context.TopMembersByMessages(topK: 3).Select(m => m.MemberId).ToList();
        var allIds = context.UsersStatistics.Select(u => u.MemberId).ToList();

        var series = new List<TestSeries>();
        series.AddRange(allIds.AsEnumerable().Reverse().Select(id => new TestSeries(id, id)));
        series.Add(new(null!, "All"));

        // Act
        var selected = context.SelectGroupSeries(series, s => s.UserId, topK: 3);

        // Assert
        selected.Should().HaveCount(4);
        selected[0].Series.Label.Should().Be("All");
        selected[0].Color.Should().Be(UserColorsPalette.Aggregate);

        var colorMap = context.UserColorMap;
        selected.Skip(1).Select(s => s.Series.UserId).Should().Equal(topIds);
        selected.Skip(1).Should().OnlyContain(s => s.Color == colorMap[s.Series.UserId]);
    }

    [Fact]
    public void SelectGroupSeries_PastTheColorBudget_GivesTheMembersTheLegendFoldsShadesOfTheirOwn()
    {
        // Arrange
        const int topK = UserColorsPalette.TopColorCount + 3;
        var context = BuildGroupContext(userCount: topK + 2);
        var series = context.UsersStatistics.Select(u => new TestSeries(u.MemberId, u.MemberId)).ToList();

        // Act
        var selected = context.SelectGroupSeries(series, s => s.UserId, topK);

        // Assert
        var colors = selected.Select(s => s.Color).ToList();
        colors.Should().HaveCount(topK);
        colors.Take(UserColorsPalette.TopColorCount).Should().Equal(
            selected.Take(UserColorsPalette.TopColorCount).Select(s => context.UserColorMap[s.Series.UserId]));
        colors.Skip(UserColorsPalette.TopColorCount).Should().Equal(UserColorsPalette.OutsideLegend.Take(3));
    }

    [Fact]
    public void GetUserStatistics_ByRealId_ReturnsThatMembersScope()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 8);
        var member = context.UsersStatistics[3];

        // Act
        var resolved = context.GetUserStatistics(member.MemberId);

        // Assert
        resolved.Should().BeSameAs(member);
    }

    [Fact]
    public void GetUserStatistics_WithNullId_ReturnsTheAggregateScope()
    {
        // Arrange & Act
        var context = BuildGroupContext(userCount: 8);

        var resolved = context.GetUserStatistics(null);

        // Assert
        resolved.Should().BeSameAs(context.AllUsersStatistics);
        resolved.User.Should().BeNull();
    }

    [Fact]
    public void GetUserStatistics_ForUnknownId_Throws_WithTheIdInTheMessage()
    {
        // Arrange
        var context = BuildGroupContext(userCount: 8);

        // Act
        var act = () => context.GetUserStatistics("no-such-member");

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*no-such-member*");
    }

    [Theory]
    [InlineData(3, new[] { 1, 2, 3 }, new[] { 4, 5 })]
    [InlineData(4, new[] { 1, 2, 3, 4, 5 }, new int[0])]
    [InlineData(5, new[] { 1, 2, 3, 4, 5 }, new int[0])]
    [InlineData(10, new[] { 1, 2, 3, 4, 5 }, new int[0])]
    public void SplitTopK_KeepsTheRankedOrder_AndCutsNoTailOfOne(int topK, int[] expectedTop, int[] expectedTail)
    {
        // Arrange
        int[] ranked = [1, 2, 3, 4, 5];

        // Act
        var (top, tail) = GroupPresentationContext.SplitTopK(ranked, topK);

        // Assert
        top.Should().Equal(expectedTop);
        tail.Should().Equal(expectedTail);
    }

    [Fact]
    public void OthersLabel_NamesTheFoldedTailWithItsCount() =>
        GroupPresentationContext.OthersLabel(21).Should().Be("Others (21)");

    private sealed record TestSeries(string UserId, string Label);

    private static readonly BreakdownColumn MessagesColumn =
        new("Messages", members => members.Sum(m => m.CountStatistics.MessagesCount).ToString(CultureInfo.InvariantCulture));

    private static GroupPresentationContext BuildGroupContext(int userCount) => new(Analyses.Group(userCount));

    private static GroupPresentationContext BuildPrivateContext() => new(Analyses.Private());
}
