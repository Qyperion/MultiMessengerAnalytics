using AntDesign;
using AntDesign.TableModels;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class GroupBreakdownSortingTests
{
    private static readonly GroupBreakdownRow Alice = Row(1, "Alice", 9, 0.5);
    private static readonly GroupBreakdownRow Bob = Row(2, "Bob", 7, 0.9);
    private static readonly GroupBreakdownRow Carol = Row(3, "Carol", 7, null);
    private static readonly GroupBreakdownRow Others =
        new(4, "Others (2)", 3, ["3", "—"], IsOthers: true) { SortValues = [null, null] };

    private static readonly IReadOnlyList<GroupBreakdownRow> Ranked = [Alice, Bob, Carol, Others];

    [Fact]
    public void SortedBy_Descending_PutsTheBiggestFirst_TiesInRankOrder_AndOthersLast()
    {
        // Act
        var sorted = GroupBreakdown.SortedBy(Ranked, columnIndex: 0, descending: true);

        // Assert
        sorted.Should().Equal(Alice, Bob, Carol, Others);
    }

    [Fact]
    public void SortedBy_Ascending_StillKeepsOthersLast()
    {
        // Act
        var sorted = GroupBreakdown.SortedBy(Ranked, columnIndex: 0, descending: false);

        // Assert
        sorted.Should().Equal(Bob, Carol, Alice, Others);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SortedBy_PutsAMemberWithoutAValueAfterTheRest(bool descending)
    {
        // Act
        var sorted = GroupBreakdown.SortedBy(Ranked, columnIndex: 1, descending);

        // Assert
        sorted.Should().Equal(descending ? [Bob, Alice, Carol, Others] : [Alice, Bob, Carol, Others]);
    }

    [Fact]
    public void IsSortable_WhenSomeMemberHasAValueInTheColumn()
    {
        // Arrange
        var breakdown = new GroupBreakdown(["Replies", "Reply %", "Top reactions"], [
            Alice with { SortValues = [9, 0.5, null] },
            Carol with { SortValues = [7, null, null] },
            Others with { SortValues = [null, null, null] },
        ]);

        // Act & Assert
        breakdown.IsSortable(0).Should().BeTrue();
        breakdown.IsSortable(1).Should().BeTrue();
        breakdown.IsSortable(2).Should().BeFalse("no member has a number in it");
    }

    [Fact]
    public void IsSortable_NotWhenARowHasNoPlaceForTheColumn()
    {
        // Arrange
        var breakdown = new GroupBreakdown(["Replies"], [Alice, Others with { SortValues = [] }]);

        // Act & Assert
        breakdown.IsSortable(0).Should().BeFalse();
    }

    [Fact]
    public void ARowWithoutACellForTheColumn_ShowsItBlank()
    {
        // Arrange
        var row = new GroupBreakdownRow(1, "Alice", 3, ["3"], IsOthers: false);

        // Act & Assert
        row.CellAt(0).Should().Be("3");
        row.CellAt(1).Should().Be(BreakdownColumn.BlankCell);
    }

    [Fact]
    public void SumColumn_FoldsTheTailIntoATotal_AndSortsByEachMembersCount()
    {
        // Arrange
        var (alice, bob) = TwoMembers();
        var column = BreakdownColumn.Sum("Messages", member => member.CountStatistics.MessagesCount);

        // Act & Assert
        column.Format([alice, bob]).Should().Be(NumberFormat.Integer(alice.CountStatistics.MessagesCount + bob.CountStatistics.MessagesCount));
        column.SortValue!(alice).Should().Be(alice.CountStatistics.MessagesCount);
        column.IsBlankFor(alice).Should().BeFalse();
    }

    [Fact]
    public void SumColumn_BlankWhenZero_LeavesAMemberWithNoneBlank()
    {
        // Arrange
        var (alice, bob) = TwoMembers();
        var column = BreakdownColumn.Sum("Calls", member => member == alice ? 0 : 3, blankWhenZero: true);

        // Act & Assert
        column.IsBlankFor(alice).Should().BeTrue();
        column.IsBlankFor(bob).Should().BeFalse();
        column.Format([alice]).Should().Be("0");
    }

    [Fact]
    public void PerMemberColumn_ShowsTheMembersValue_AndADashOnTheFoldedRowOrWithoutOne()
    {
        // Arrange
        var (alice, bob) = TwoMembers();
        var column = BreakdownColumn.PerMember(
            "Avg response", member => member == alice ? 90.0 : null, value => NumberFormat.Integer(value));

        // Act & Assert
        column.Format([alice]).Should().Be("90");
        column.Format([bob]).Should().Be(BreakdownColumn.BlankCell);
        column.Format([alice, bob]).Should().Be(BreakdownColumn.BlankCell);
        column.SortValue!(alice).Should().Be(90);
        column.SortValue!(bob).Should().BeNull();
    }

    [Fact]
    public void ClickingAHeader_SortsTheRows_AndTheExpandedTail_WithOthersLast()
    {
        // Arrange
        var dave = Row(5, "Dave", 1, 0.2);
        var erin = Row(6, "Erin", 2, 0.8);
        var table = new TestTable(new GroupBreakdown(["Replies", "Reply %"], Ranked) { TailRows = [dave, erin] });

        // Act
        table.Sort(columnIndex: 1, SortDirection.Descending);

        // Assert
        table.Rows.Should().Equal(Bob, Alice, Carol, Others);
        table.Tail.Should().Equal(erin, dave);
        table.Rows.Select(row => row.Rank).Should().Equal(2, 1, 3, 4);
    }

    [Fact]
    public void AThirdClick_PutsTheRankingBack()
    {
        // Arrange
        var table = new TestTable(new GroupBreakdown(["Replies", "Reply %"], Ranked));
        table.Sort(columnIndex: 1, SortDirection.Ascending);

        // Act
        table.Sort(columnIndex: 1, SortDirection.None);

        // Assert
        table.Rows.Should().Equal(Ranked);
    }

    [Fact]
    public void ALabelColumn_HasNoSortPath()
    {
        // Arrange
        var table = new TestTable(new GroupBreakdown(["Replies", "Top reactions"], [
            Alice with { SortValues = [9, null] },
            Others with { SortValues = [null, null] },
        ]));

        // Act & Assert
        table.PathOf(0).Should().NotBeNull();
        table.PathOf(1).Should().BeNull();
    }

    [Fact]
    public void ABreakdownWithOtherColumns_DropsTheSort()
    {
        // Arrange
        var table = new TestTable(new GroupBreakdown(["Replies", "Reply %"], Ranked));
        table.Sort(columnIndex: 1, SortDirection.Descending);

        // Act
        table.Show(new GroupBreakdown(["Replies", "Reply %"], Ranked) { BlankColumns = new HashSet<int> { 1 } });

        // Assert
        table.Rows.Should().Equal(Ranked);
    }

    [Fact]
    public void ANewBreakdownWithTheSameColumns_KeepsTheSort()
    {
        // Arrange
        var table = new TestTable(new GroupBreakdown(["Replies", "Reply %"], Ranked));
        table.Sort(columnIndex: 1, SortDirection.Descending);

        // Act
        table.Show(new GroupBreakdown(["Replies", "Reply %"], [Alice, Bob, Others]));

        // Assert
        table.Rows.Should().Equal(Bob, Alice, Others);
    }

    private static GroupBreakdownRow Row(int rank, string name, double replies, double? replyShare) =>
        new(rank, name, replies, [replies.ToString(CultureInfo.InvariantCulture), replyShare?.ToString(CultureInfo.InvariantCulture) ?? "—"], IsOthers: false, UserId: name)
        {
            SortValues = [replies, replyShare],
        };

    private static (UserMessagesStatistics Alice, UserMessagesStatistics Bob) TwoMembers()
    {
        var context = new GroupPresentationContext(Analyses.Group(2));
        return (context.UsersStatistics[0], context.UsersStatistics[1]);
    }

    private sealed class TestTable : GroupBreakdownTableComponent
    {
        public TestTable(GroupBreakdown breakdown) => Show(breakdown);

        public IReadOnlyList<GroupBreakdownRow> Rows => TableRows;

        public IReadOnlyList<GroupBreakdownRow> Tail => TableTailRows;

        public string? PathOf(int columnIndex) => SortValuePath(columnIndex);

        public void Show(GroupBreakdown breakdown)
        {
            Breakdown = breakdown;
            OnParametersSet();
        }

        public void Sort(int columnIndex, SortDirection direction) =>
            OnTableChange(new QueryModel<GroupBreakdownRow>(
                pageIndex: 1, pageSize: Breakdown.Rows.Count, startIndex: 0,
                [new SortModel<double?>(columnIndex + 2, priority: 0, SortValuePath(columnIndex)!, direction)], []))
                .GetAwaiter().GetResult();
    }
}
