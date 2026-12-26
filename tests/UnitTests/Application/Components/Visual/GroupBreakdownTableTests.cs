using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class GroupBreakdownTableTests
{
    private static readonly GroupBreakdownRow Named = new(1, "Alice", 9, ["9"], IsOthers: false);
    private static readonly GroupBreakdownRow Others = new(3, "Others (2)", 5, ["5"], IsOthers: true);

    [Fact]
    public void OnlyOthersRow_WithATail_IsExpandable()
    {
        // Arrange
        var tail = new List<GroupBreakdownRow>
        {
            new(3, "Carol", 3, ["3"], IsOthers: false),
            new(4, "Dave", 2, ["2"], IsOthers: false),
        };

        // Act
        var table = new TestTable(new GroupBreakdown(["Messages"], [Named, Others]) { TailRows = tail });

        // Assert
        table.CanExpand(Others).Should().BeTrue();
        table.CanExpand(Named).Should().BeFalse();
    }

    [Fact]
    public void OthersRow_WithoutTail_IsNotExpandable()
    {
        // Arrange & Act
        var table = new TestTable(new GroupBreakdown(["Messages"], [Others]));

        // Assert
        table.CanExpand(Others).Should().BeFalse();
    }

    [Fact]
    public void OthersRow_HoldsNoPlaceInTheRanking()
    {
        // Act & Assert
        (TestTable.RankOf(Named), TestTable.RankOf(Others)).Should().Be(("1", ""));
    }

    [Fact]
    public void ATable_WithoutATail_HasNothingToExpand()
    {
        // Arrange
        var tail = new List<GroupBreakdownRow> { new(3, "Carol", 3, ["3"], IsOthers: false) };

        // Act & Assert
        new TestTable(new GroupBreakdown(["Messages"], [Named])).Expands.Should().BeFalse();
        new TestTable(new GroupBreakdown(["Messages"], [Named, Others]) { TailRows = tail }).Expands.Should().BeTrue();
    }

    [Fact]
    public void ATagColumn_StandsLeft_AndLeavesTheFoldedDashPlain()
    {
        // Arrange
        var named = new GroupBreakdownRow(1, "Alice", 9, ["9", "Links"], IsOthers: false);
        var others = new GroupBreakdownRow(2, "Others (2)", 5, ["5", BreakdownColumn.BlankCell], IsOthers: true);
        var table = new TestTable(new GroupBreakdown(["Posts", "Top type"], [named, others]) { TagColumns = new HashSet<int> { 1 } });

        // Act & Assert
        (table.Align(0), table.Align(1)).Should().Be((AntDesign.ColumnAlign.Right, AntDesign.ColumnAlign.Left));
        (table.IsTag(named, 1), table.IsTag(others, 1), table.IsTag(named, 0)).Should().Be((true, false, false));
    }

    [Fact]
    public void InsideADialog_EachBarTakesItsMembersLegendColor()
    {
        // Arrange
        var alice = Named with { UserId = "alice" };
        var bob = new GroupBreakdownRow(2, "Bob", 7, ["7"], IsOthers: false, UserId: "bob");
        var colorMap = new Dictionary<string, string>
        {
            ["alice"] = UserColorsPalette.Primary,
            ["bob"] = UserColorsPalette.Secondary,
        };
        var table = new TestTable(new GroupBreakdown(["Messages"], [alice, bob]), colorMap);

        // Act & Assert
        table.ColorOf(alice).Should().Be(UserColorsPalette.Primary);
        table.ColorOf(bob).Should().Be(UserColorsPalette.Secondary);
    }

    [Fact]
    public void InsideADialog_AMemberTheLegendFoldsOntoTheNeutral_TakesAnOutsideLegendShade()
    {
        // Arrange
        var alice = Named with { UserId = "alice" };
        var folded = new GroupBreakdownRow(2, "Carol", 5, ["5"], IsOthers: false, UserId: "carol");
        var colorMap = new Dictionary<string, string>
        {
            ["alice"] = UserColorsPalette.Primary,
            ["carol"] = UserColorsPalette.Others,
        };
        var table = new TestTable(new GroupBreakdown(["Replies"], [alice, folded]), colorMap);

        // Act & Assert
        table.ColorOf(alice).Should().Be(UserColorsPalette.Primary);
        table.ColorOf(folded).Should().Be(UserColorsPalette.OutsideLegend[0]);
    }

    [Fact]
    public void OutsideADialog_EveryBarKeepsThePrimaryColor()
    {
        // Arrange
        var table = new TestTable(new GroupBreakdown(["Messages"], [Named with { UserId = "chat-1" }]));

        // Act & Assert
        table.ColorOf(table.Breakdown.Rows[0]).Should().Be(UserColorsPalette.Primary);
    }

    [Fact]
    public void ChartHeight_GrowsWithTheNamedRows_SoTwoMembersStayTwoThinBars()
    {
        // Arrange
        var two = new TestTable(new GroupBreakdown(["Messages"], [Named, Named with { Rank = 2 }, Others]));
        var ten = new TestTable(new GroupBreakdown(
            ["Messages"], Enumerable.Range(1, 10).Select(rank => Named with { Rank = rank }).ToList()));

        // Act & Assert
        two.Height.Should().BeLessThan(ten.Height);
        two.Height.Should().BeLessThan(200);
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData(1, 1)]
    public void BarValueDecimals_CapsTheBarLabels_AndTheValueAxisTicks(int? barValueDecimals, int expected)
    {
        // Arrange
        var table = new TestTable(new GroupBreakdown(["Balance"], [Named]), barValueDecimals: barValueDecimals);

        // Act
        var (labels, ticks) = table.Formatters();

        // Assert
        var expectedCall = string.Create(CultureInfo.InvariantCulture, $"numberUpTo(val, {expected})");
        labels.Should().Contain(expectedCall);
        ticks.Should().Contain(expectedCall);
    }

    [Fact]
    public void FixedBarValueDecimals_PinsTheBarLabels_ButLeavesTheTicksTrimmed()
    {
        // Arrange
        var table = new TestTable(new GroupBreakdown(["Balance"], [Named]), barValueDecimals: 2, fixedBarValueDecimals: true);

        // Act
        var (labels, ticks) = table.Formatters();

        // Assert
        labels.Should().Contain("regionalFormat.number(val, 2)");
        ticks.Should().Contain("numberUpTo(val, 2)");
    }

    [Fact]
    public void ABlankColumn_IsLeftOutOfTheTable_WhileItsNeighboursKeepTheirHints()
    {
        // Arrange
        var breakdown = new GroupBreakdown(["Reactions", "Top reactions", "Replies"], [Named with { Cells = ["0", "—", "9"] }])
        {
            ColumnHints = [null, "Emoji", "Replies drawn"],
            BlankColumns = new HashSet<int> { 1 },
        };
        var table = new TestTable(breakdown);

        // Act
        var shown = table.Columns();

        // Assert
        shown.Should().Equal(0, 2);
        shown.Select(breakdown.ColumnHintAt).Should().Equal(null, "Replies drawn");
    }

    [Theory]
    [InlineData(BarValueUnit.Seconds, "regionalFormat.duration(val)")]
    [InlineData(BarValueUnit.Minutes, "regionalFormat.durationToTheMinute(val)")]
    public void ADurationBar_ReadsItsTooltipInItsOwnUnit(BarValueUnit unit, string expectedCall)
    {
        // Arrange
        var table = new TestTable(new GroupBreakdown(["Median response"], [Named]), barValueUnit: unit);

        // Act
        var tooltip = table.Tooltip();

        // Assert
        tooltip.Should().Contain(expectedCall);
    }

    [Fact]
    public void ADurationBar_ReadsItsLabelsAndTicksAsTheTableBesideIt_OnRoundSpansOfTime()
    {
        // Arrange
        var rows = new[]
        {
            new GroupBreakdownRow(1, "Alice", 212, ["3m 32s"], IsOthers: false),
            new GroupBreakdownRow(2, "Bob", 118, ["1m 58s"], IsOthers: false),
        };
        var table = new TestTable(new GroupBreakdown(["Median response"], rows), barValueUnit: BarValueUnit.Seconds);

        // Act
        var (labels, ticks) = table.Formatters();

        // Assert
        labels.Should().Contain("regionalFormat.duration(val)");
        ticks.Should().Contain("regionalFormat.duration(val)");
        var (max, steps) = table.ValueAxis();
        max.Should().Be(240.0);
        steps.Should().Be(4);
    }

    [Fact]
    public void ANumberBar_ReadsItsTooltipAsANumber()
    {
        // Arrange
        var table = new TestTable(new GroupBreakdown(["Messages"], [Named]));

        // Act & Assert
        table.Tooltip().Should().Contain("regionalFormat.tooltipValue(val)");
    }

    [Fact]
    public void TheBarsNameAxis_FitsTheLongestNamedRow()
    {
        // Arrange
        var table = new TestTable(new GroupBreakdown(["Messages"], [Named, Named with { Rank = 2, Name = "Solomiia Vyhadanenko" }, Others]));

        // Act
        var minWidth = table.NameAxisMinWidth();

        // Assert
        minWidth.Should().Be("Solomiia Vyhadanenko".Length * 7);
    }

    [Fact]
    public void TwoBars_LeaveTheNameAxisUntitled_WhileThreeKeepItsTitle()
    {
        // Arrange
        var two = new TestTable(new GroupBreakdown(["Messages"], [Named, Named with { Rank = 2 }, Others]));
        var three = new TestTable(new GroupBreakdown(["Messages"], [Named, Named with { Rank = 2 }, Named with { Rank = 3 }]));

        // Act & Assert
        two.NameAxisTitle().Should().BeNull();
        three.NameAxisTitle().Should().Equal(["Member"]);
    }
    [Fact]
    public void ABarSplitInTwo_StacksThePairOfCategories_UnderALegend()
    {
        // Arrange
        var row = Named with { Cells = ["6", "3"], SortValues = [6, 3] };
        var whole = new TestTable(new GroupBreakdown(["Replies sent", "Replies received"], [row]));
        var split = new TestTable(new GroupBreakdown(["Replies sent", "Replies received"], [row]), barSplit: (0, 1));

        // Act
        var options = split.Options();

        // Assert
        options.Chart.Stacked.Should().BeTrue();
        options.Colors.Should().Equal(SeriesColorsPalette.CategoryPair);
        options.Legend.Position.Should().Be(ApexCharts.LegendPosition.Top);
        options.Legend.Show.Should().NotBe(false);
        split.Height.Should().BeGreaterThan(whole.Height);
        whole.Options().Legend.Show.Should().BeFalse();
        whole.Options().Chart.Stacked.Should().NotBe(true);
    }

    private sealed class TestTable : GroupBreakdownTableComponent
    {
        public TestTable(
            GroupBreakdown breakdown, IReadOnlyDictionary<string, string>? colorMap = null, int? barValueDecimals = null,
            bool fixedBarValueDecimals = false, BarValueUnit barValueUnit = BarValueUnit.Number, (int First, int Second)? barSplit = null)
        {
            Breakdown = breakdown;
            MemberColors = colorMap is null ? null : new MemberColors(AnyAnalysis, colorMap);
            if (barValueDecimals is { } decimals)
                BarValueDecimals = decimals;
            FixedBarValueDecimals = fixedBarValueDecimals;
            BarValueUnit = barValueUnit;
            BarSplit = barSplit;
        }

        private static readonly DialogAnalysisResult AnyAnalysis = Analyses.PrivateChat(
            "g", "Group", [new Message { MessageId = "m", FromId = "u", Date = new DateTime(2024, 1, 1), Text = "hi" }],
            [new User { Id = "u", FirstName = "U" }]);

        public bool CanExpand(GroupBreakdownRow row) => RowHasExpandableTail(row);

        public bool Expands => HasTail;

        public static string RankOf(GroupBreakdownRow row) => RankText(row);

        public AntDesign.ColumnAlign Align(int columnIndex) => AlignOf(columnIndex);

        public bool IsTag(GroupBreakdownRow row, int columnIndex) => IsTagCell(row, columnIndex);

        public string ColorOf(GroupBreakdownRow row) => BarColor(row);

        public int Height => ChartHeight;

        public IReadOnlyList<int> Columns()
        {
            OnParametersSet();
            return ShownColumns;
        }

        public ApexCharts.ApexChartOptions<GroupBreakdownRow> Options()
        {
            OnParametersSet();
            return BarOptions;
        }

        public (string? Labels, string? Ticks) Formatters()
        {
            OnParametersSet();
            return (BarOptions.DataLabels.Formatter, BarOptions.Xaxis.Labels.Formatter);
        }

        public (object? Max, object? TickAmount) ValueAxis()
        {
            OnParametersSet();
            return (BarOptions.Xaxis.Max, BarOptions.Xaxis.TickAmount);
        }

        public string? Tooltip()
        {
            OnParametersSet();
            return BarOptions.Tooltip?.Y?.Formatter;
        }

        public double? NameAxisMinWidth()
        {
            OnParametersSet();
            return BarOptions.Yaxis[0].Labels.MinWidth;
        }

        public IEnumerable<string>? NameAxisTitle()
        {
            OnParametersSet();
            return BarOptions.Yaxis[0].Title?.Text;
        }
    }
}
