using ApexCharts;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Text.Json;

using Xunit;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class ApexChartOptionsFactoryBarsTests
{
    [Fact]
    public void RankedBar_IsHorizontal_WithAFixedPixelThickness_AndPerBarLabelColors()
    {
        // Act
        var options = CreateRankedBarOptions<GroupBreakdownRow>([UserColorsPalette.Primary], "Member", "Messages");

        // Assert
        var bar = options.PlotOptions.Should().BeOfType<PlotOptions>().Subject.Bar
            .Should().BeOfType<PlotOptionsBar>().Subject;
        bar.Horizontal.Should().BeTrue();
        bar.BarHeight.Should().EndWith("px");
        options.Legend.Should().BeOfType<Legend>().Which.Show.Should().BeFalse();
        options.DataLabels.Should().BeOfType<DataLabels>().Which.Style.Should().BeOfType<DataLabelsStyle>()
            .Which.Colors.Should().ContainSingle().Which.Should().StartWith("function");
    }

    [Fact]
    public void ShareOfRowBar_StacksEachRowToAHundredPercent_LabeledWithShares_AndTheCountsInTheTooltip()
    {
        // Act
        var options = CreateShareOfRowBarOptions<MediaComparisonViewModel>(UserColorsPalette.ChartColorsUsersOnly, "Media type", "Share of the type");

        // Assert
        options.Chart.Stacked.Should().BeTrue();
        options.Chart.StackType.Should().Be(StackType.Percent100);
        options.PlotOptions.Bar.Horizontal.Should().BeTrue();
        options.Xaxis.Labels.Formatter.Should().Contain("'%'");
        options.DataLabels.Formatter.Should().Contain("'%'");
        options.Tooltip.Y.Formatter.Should().Be(ApexFormatterJs.CountWithShareOfRow);
        options.Tooltip.Shared.Should().BeTrue("a row's tooltip names both sides of it");
        options.Xaxis.TickAmount.Should().Be(5);
    }

    [Fact]
    public void MirroredBar_StacksTwoHorizontalSeries_OverAnAxisSymmetricAroundZero_WithRoomForTheEndLabels()
    {
        // Act
        var options = CreateMirroredBarOptions<MirroredBarPoint>(UserColorsPalette.ChartColorsUsersOnly, "Word", "Count", peak: 200);

        // Assert
        options.Chart.Stacked.Should().BeTrue();
        options.PlotOptions.Bar.Horizontal.Should().BeTrue();
        var axis = options.Yaxis.Should().ContainSingle().Subject;
        axis.Title.Text.Should().Equal(["Word"]);
        axis.Max.Should().BeOfType<double>().Which.Should().BeGreaterThan(200, "a label stands past the longest bar's end");
        axis.Min.Should().Be(-(double)axis.Max);
        options.Colors.Should().Equal(UserColorsPalette.ChartColorsUsersOnly);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MirroredBar_ShowsMagnitudes_OnTheAxisTheLabelsAndTheTooltip(bool percent)
    {
        // Act
        var options = CreateMirroredBarOptions<MirroredBarPoint>(
            UserColorsPalette.ChartColorsUsersOnly, "Message length", "Messages", peak: 12, percent);

        // Assert
        string[] formatters = [options.Xaxis.Labels.Formatter, options.DataLabels.Formatter, options.Tooltip.Y.Formatter];
        formatters.Should().OnlyContain(formatter => formatter.Contains("Math.abs(val)"), "the left side carries negated values");
        formatters.Should().OnlyContain(formatter => formatter.Contains("'%'") == percent);
        options.DataLabels.Style.Colors.Should().Equal(AxisTextColor);
        options.DataLabels.OffsetX.Should().BePositive("the label stands outside the bar's end");
        options.PlotOptions.Bar.DataLabels.HideOverflowingLabels.Should().BeFalse("beside a long bar a short one without its number reads as none");
    }

    [Fact]
    public void MirroredBar_SavesMagnitudesToItsCsv_AndKeepsTheMenuThatOffersIt()
    {
        // Act
        var toolbar = CreateMirroredBarOptions<MirroredBarPoint>(UserColorsPalette.ChartColorsUsersOnly, "Word", "Count", peak: 12).Chart.Toolbar;

        // Assert
        toolbar.Export.Csv.ValueFormatter.Should().Be(ApexFormatterJs.MagnitudeCsvValue);
        toolbar.Show.Should().BeTrue();
        toolbar.Tools.Download.Should().Be(true);
    }

    [Fact]
    public void MirroredBar_WithoutValues_StillHasAnAxisRange()
    {
        // Act
        var options = CreateMirroredBarOptions<MirroredBarPoint>(UserColorsPalette.ChartColorsUsersOnly, "Word", "Count", peak: 0);

        // Assert
        ((double)options.Yaxis[0].Max).Should().BePositive();
    }

    [Theory]
    [InlineData(1, false, true)]
    [InlineData(3, false, true)]
    [InlineData(10, false, true)]
    [InlineData(11, false, false)]
    [InlineData(2.5, false, false)]
    [InlineData(3, true, false)]
    public void MirroredBar_OfAFewCounts_StepsItsAxisByOne(double peak, bool percent, bool stepsByOne)
    {
        // Act
        var options = CreateMirroredBarOptions<MirroredBarPoint>(UserColorsPalette.ChartColorsUsersOnly, "Word", "Count", peak, percent);

        // Assert
        options.Xaxis.StepSize.Should().Be(stepsByOne ? 1 : null);
    }

    [Fact]
    public void MirroredBar_TooltipShowsBothSidesOfTheRow()
    {
        // Act
        var options = CreateMirroredBarOptions<MirroredBarPoint>(UserColorsPalette.ChartColorsUsersOnly, "Word", "Count", peak: 50);

        // Assert
        options.Tooltip.Shared.Should().BeTrue();
        options.Tooltip.Intersect.Should().BeFalse();
    }

    [Fact]
    public void MirroredBar_GrowsByRow_AndGivesAnEmojiRowMoreRoom()
    {
        // Act
        int words = MirroredBarChartHeight(20);
        int emojis = MirroredBarChartHeight(20, emojiCategories: true);

        // Assert
        (MirroredBarChartHeight(21) - words).Should().BePositive();
        emojis.Should().BeGreaterThan(words);
        CreateMirroredBarOptions<MirroredBarPoint>(UserColorsPalette.ChartColorsUsersOnly, "Emoji", "Count", 5, emojiCategories: true)
            .Yaxis[0].Labels.Style.FontSize.Should().EndWith("px");
    }

    [Fact]
    public void ColumnLabels_StandAboveTheColumns_InTheAxisTextColor_WithoutAShadow()
    {
        // Act
        var options = UseLabelsAboveColumns(CreateChartOptions<ChartPoint>(yAxisTitle: "Sessions", xAxisTitle: "Session duration"));

        // Assert
        options.PlotOptions.Should().BeOfType<PlotOptions>().Subject.Bar.Should().BeOfType<PlotOptionsBar>().Subject.DataLabels
            .Should().BeOfType<PlotOptionsBarDataLabels>().Which.Position.Should().Be(BarDataLabelPosition.Top);
        var labels = options.DataLabels.Should().BeOfType<DataLabels>().Subject;
        labels.OffsetY.Should().BeNegative("the label is lifted from the column's top edge to above it");
        labels.Style.Should().BeOfType<DataLabelsStyle>().Which.Colors.Should().Equal(AxisTextColor);
        labels.DropShadow.Should().BeOfType<DropShadow>().Which.Enabled.Should().BeFalse();
    }

    [Fact]
    public void ColumnLabels_LeaveTheTallestColumnsLabelRoomUnderTheAxisTop_ThroughAFunctionTheChartEvaluates()
    {
        // Act
        var options = UseLabelsAboveColumns(CreateChartOptions<ChartPoint>(yAxisTitle: "Replies", xAxisTitle: "Response time bucket"));

        // Assert
        using var max = JsonDocument.Parse(JsonSerializer.Serialize(options.Yaxis[0].Max));
        max.RootElement.GetProperty("@eval").GetString().Should().StartWith("function(max)");
        options.Yaxis[0].Title.Text.Should().Equal(["Replies"], "the axis keeps its title and formatter");
        options.Yaxis[0].Labels.Formatter.Should().NotBeNull();
    }

    [Fact]
    public async Task ColumnLabels_OverAWholePeak_EndTheAxisAWholeStepAbove_AndOverAFractionalOneAHalfStepAbove()
    {
        // Arrange
        var options = UseLabelsAboveColumns(CreateChartOptions<ChartPoint>(yAxisTitle: "Messages", xAxisTitle: "Last character"));
        using var max = JsonDocument.Parse(JsonSerializer.Serialize(options.Yaxis[0].Max));
        string function = max.RootElement.GetProperty("@eval").GetString()!;
        string script = $"const max = {function};\nconsole.log(JSON.stringify([1, 2, 4, 1.5, 120].map(peak => max(peak))));";

        // Act
        var run = await NodeRunner.RunAsync("--input-type=commonjs", script, "the axis functions are not run");

        // Assert
        run.ExitCode.Should().Be(0, run.Errors);
        JsonSerializer.Deserialize<double[]>(run.Output).Should().Equal(2, 3, 5, 2, 150);
    }

    [Fact]
    public void ValueAxis_ForcesTheNiceScale_SoACountAxisStepsByWholeNumbers()
    {
        // Act
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Messages", xAxisTitle: "Last character");

        // Assert
        options.Yaxis[0].ForceNiceScale.Should().BeTrue();
    }

    [Fact]
    public void TimeBucketHistogram_PutsWholeNumberCountsAboveVerticalColumns()
    {
        // Act
        var options = CreateTimeBucketHistogramOptions(
            "Replies", "Response time bucket", [new MinuteBucket(0, 1, 1), new MinuteBucket(1, null, 0)]);

        // Assert
        options.PlotOptions.Bar.Horizontal.Should().BeFalse();
        options.PlotOptions.Bar.DataLabels.Position.Should().Be(BarDataLabelPosition.Top);
        options.Yaxis[0].Title.Text.Should().Equal(["Replies"]);
        options.Yaxis[0].Min.Should().Be(0);
        options.Yaxis[0].ForceNiceScale.Should().BeFalse("a peak of one keeps whole ticks instead of 0.2 steps");
        options.Colors.Should().Equal([SeriesColorsPalette.WholeConversation]);
    }

    [Fact]
    public void ColumnLabels_KeepAHistogramsOwnBarShape()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Replies", xAxisTitle: "Response time bucket");
        options.PlotOptions = new PlotOptions { Bar = new PlotOptionsBar { Horizontal = false, BorderRadius = 4, ColumnWidth = "70%" } };
        options.DataLabels = new DataLabels { Enabled = true };

        // Act
        UseLabelsAboveColumns(options);

        // Assert
        options.PlotOptions.Bar.ColumnWidth.Should().Be("70%");
        options.PlotOptions.Bar.BorderRadius.Should().Be(4);
        options.DataLabels.Enabled.Should().BeTrue();
        options.PlotOptions.Bar.DataLabels.Position.Should().Be(BarDataLabelPosition.Top);
    }

    [Fact]
    public void RankedBarLabels_SwitchToDarkTextAtTheCutOffOfTheHtmlBars()
    {
        // Act
        var options = CreateRankedBarOptions<GroupBreakdownRow>([UserColorsPalette.Primary], "Member", "Messages");

        // Assert
        BarLabel.DarkFromLuminance.Should().Be(0.3);
        options.DataLabels.Style.Colors.Should().ContainSingle()
            .Which.Should().Contain($"luminance > 0.3 ? '{BarLabel.Dark}' : '{BarLabel.Light}'");
    }

    [Fact]
    public void HorizontalAndStackedBars_KeepTheirLabelsInside()
    {
        // Act
        var ranked = UseLabelsAboveColumns(CreateRankedBarOptions<GroupBreakdownRow>([UserColorsPalette.Primary], "Member", "Messages"));
        var stacked = UseLabelsAboveColumns(CreateChartOptions<ChartPoint>(yAxisTitle: "Calls", xAxisTitle: "Duration", stacked: true));

        // Assert
        ranked.PlotOptions.Bar.DataLabels.Should().BeNull();
        ranked.DataLabels.OffsetY.Should().BeNull();
        ranked.DataLabels.Style.Should().BeOfType<DataLabelsStyle>()
            .Which.Colors.Should().ContainSingle().Which.Should().StartWith("function", "the per-bar contrast stays");
        ranked.Yaxis[0].Max.Should().BeNull();
        stacked.PlotOptions.Should().BeNull();
        stacked.DataLabels.Should().BeNull();
        stacked.Yaxis[0].Max.Should().BeNull();
    }

    [Fact]
    public void EmojiCategoryLabels_GrowTheAxisFont_AndTheChartWithIt()
    {
        // Act
        var options = UseEmojiCategoryLabels(CreateChartOptions<GroupBreakdownRow>(yAxisTitle: "Count", xAxisTitle: "Emoji"));

        // Assert
        options.Xaxis.Labels.Style.Should().BeOfType<AxisLabelStyle>().Which.FontSize.Should().Be("26px");
        options.Xaxis.Title.Should().BeOfType<AxisTitle>().Which.OffsetY.Should().BeNegative("the title stays inside the chart");
        EmojiCategoryChartHeight(350).Should().Be(378);
    }

    [Fact]
    public void HorizontalBar_LeavesAMemberNameMadeOfDigitsUngrouped()
    {
        // Act
        var options = CreateRankedBarOptions<GroupBreakdownRow>([UserColorsPalette.Primary], "Member", "Messages");

        // Assert
        options.Xaxis.Labels.Formatter.Should().Contain("typeof val !== 'number'");
        options.Yaxis[0].Labels.Formatter.Should().Contain("if (typeof val !== 'string') return val;")
            .And.NotContain("regionalFormat");
    }

    [Fact]
    public void RankedBar_CutsALongNameByLength_OnAnAxisWideEnoughToShowTheCut()
    {
        // Act
        var options = CreateRankedBarOptions<GroupBreakdownRow>([UserColorsPalette.Primary], "Chat", "Messages");

        // Assert
        var labels = options.Yaxis[0].Labels;
        labels.MaxWidth.Should().BeGreaterThan(160, "ApexCharts' own 160 px default cut short names it had room for");
        labels.Formatter.Should().Contain("chars.length <= 32").And.Contain("chars.slice(0, 31)").And.Contain("'…'");
        options.Tooltip.X.Formatter.Should().Contain("series.data[opts.dataPointIndex]", "the tooltip names the chat in full");
    }

    [Fact]
    public void FitNameAxis_CountsAStyledNameByItsCharacters_NotItsUtf16Units()
    {
        // Arrange
        var options = CreateRankedBarOptions<GroupBreakdownRow>([UserColorsPalette.Primary], "Member", "Messages");

        // Act
        FitNameAxis(options, ["𝒱𝓎𝒹𝓊𝓂𝒶𝓃𝒶𝒾𝒶", "Solomiia Vyhadanenko"]);

        // Assert
        options.Yaxis[0].Labels.MinWidth.Should().Be("Solomiia Vyhadanenko".Length * 7, "the styled name has as many UTF-16 units in half the letters");
    }

    [Fact]
    public void FitNameAxis_CountsANameAsCut()
    {
        // Arrange
        var options = CreateRankedBarOptions<GroupBreakdownRow>([UserColorsPalette.Primary], "Member", "Messages");

        // Act
        FitNameAxis(options, [new string('a', 60)]);

        // Assert
        options.Yaxis[0].Labels.MinWidth.Should().Be(BarLabel.NameMaxChars * 7);
    }

    [Fact]
    public void FitNameAxis_StaysWithinTheAxisMaximum()
    {
        // Arrange
        var options = CreateRankedBarOptions<GroupBreakdownRow>([UserColorsPalette.Primary], "Member", "Messages");

        // Act
        FitNameAxis(options, [new string('a', 60)], cutAtChars: 50);

        // Assert
        var labels = options.Yaxis[0].Labels;
        labels.MinWidth.Should().Be(labels.MaxWidth);
    }

    [Fact]
    public void FitNameAxis_CountsATimelineNameUpToItsOwnCut()
    {
        // Arrange
        var options = CreateTimelineRowsOptions<GroupBreakdownRow>([]);

        // Act
        FitNameAxis(options, [new string('a', 30)], TimelineRowNameMaxChars);

        // Assert
        options.Yaxis[0].Labels.MinWidth.Should().Be(TimelineRowNameMaxChars * 7);
    }

    [Theory]
    [InlineData("2016-11-26", "2026-12-22", "2016-01-01", "2027-01-01")]
    [InlineData("2016-11-26", "2027-01-01", "2016-01-01", "2027-01-01")]
    [InlineData("2018-11-12", "2019-09-29", "2018-11-01", "2019-10-01")]
    [InlineData("2018-11-12", "2019-10-01", "2018-11-01", "2019-10-01")]
    public void TimelineRowsAxis_StartsOnTheFirstDayOfTheYearOrForAShortSpanOfTheMonth(
        string first, string end, string axisStart, string axisEnd)
    {
        // Arrange
        var options = CreateTimelineRowsOptions<GroupBreakdownRow>([]);

        // Act
        FitTimelineRowsAxis(options, Day(first), Day(end));

        // Assert
        options.Xaxis.Min.Should().Be(ChartTime.ExactAxisMs(Day(axisStart)));
        options.Xaxis.Max.Should().Be(ChartTime.ExactAxisMs(Day(axisEnd)));

        static DateTime Day(string day) => DateTime.Parse(day, System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    public void FitNameAxis_WithoutNames_LeavesTheAxisToApexCharts()
    {
        // Arrange
        var options = CreateRankedBarOptions<GroupBreakdownRow>([UserColorsPalette.Primary], "Member", "Messages");

        // Act
        FitNameAxis(options, []);

        // Assert
        options.Yaxis[0].Labels.MinWidth.Should().BeNull();
    }

    [Fact]
    public void GroupedBar_CutsALongNameLikeARankedBar_AndNamesItsSeriesInTheLegend()
    {
        // Act
        var grouped = CreateGroupedBarOptions<GroupBreakdownRow>([UserColorsPalette.Primary, UserColorsPalette.Others], "Member", "Count");
        var ranked = CreateRankedBarOptions<GroupBreakdownRow>([UserColorsPalette.Primary], "Member", "Messages");

        // Assert
        grouped.PlotOptions.Bar.Horizontal.Should().BeTrue();
        grouped.Yaxis[0].Labels.Formatter.Should().Be(ranked.Yaxis[0].Labels.Formatter);
        grouped.Yaxis[0].Labels.MaxWidth.Should().Be(ranked.Yaxis[0].Labels.MaxWidth);
        grouped.Tooltip.X.Formatter.Should().Be(ranked.Tooltip.X.Formatter);
        grouped.Legend.Show.Should().NotBe(false);
        grouped.DataLabels.Style.Colors.Should().Equal(ranked.DataLabels.Style.Colors);
    }

    [Fact]
    public void MemberColumns_StartAtZero_WithTheirCountsAbove_AndNoLegend()
    {
        // Act
        var options = CreateMemberColumnOptions<GroupBreakdownRow>("Monologues", "Member");

        // Assert
        options.Yaxis[0].Min.Should().Be(0);
        options.Legend.Show.Should().BeFalse();
        options.PlotOptions.Bar.DataLabels.Position.Should().Be(BarDataLabelPosition.Top);
    }

    [Fact]
    public void RoundedColumns_KeepTheirWidth_AndTheirCountsAbove()
    {
        // Act
        var options = CreateRoundedColumnOptions<GroupBreakdownRow>(UserColorsPalette.Primary, "Messages", "Last character", "60%");

        // Assert
        options.PlotOptions.Bar.ColumnWidth.Should().Be("60%");
        options.PlotOptions.Bar.BorderRadius.Should().BeGreaterThan(0);
        options.PlotOptions.Bar.DataLabels.Position.Should().Be(BarDataLabelPosition.Top);
    }

    [Fact]
    public void PunctuationCategoryLabels_GrowTheAxisFont()
    {
        // Act
        var options = UsePunctuationCategoryLabels(CreateChartOptions<GroupBreakdownRow>(yAxisTitle: "Share %", xAxisTitle: "Punctuation mark"));

        // Assert
        options.Xaxis.Labels.Style.FontSize.Should().Be("16px");
        options.Xaxis.Labels.Style.FontWeight.Should().Be("600");
    }

    [Fact]
    public void RankedBarChartHeight_GrowsByRow_SoTwoRowsStayShort()
    {
        // Act
        var twoRows = RankedBarChartHeight(2);
        var threeRows = RankedBarChartHeight(3);
        var tenRows = RankedBarChartHeight(10);

        // Assert
        twoRows.Should().BeLessThan(200);
        (threeRows - twoRows).Should().Be(tenRows - RankedBarChartHeight(9));
        RankedBarChartHeight(0).Should().Be(RankedBarChartHeight(1));
    }

    [Theory]
    [InlineData(2, 180)]
    [InlineData(3, 212)]
    [InlineData(10, 450)]
    public void RowChartHeight_AddsAPitchPerRowAboveTheChrome_ButNeverDropsUnderTheMinimum(int rows, int expected)
    {
        // Act
        var height = RowChartHeight(rows, chromePx: 110, rowPitchPx: 34, minPx: 180);

        // Assert
        height.Should().Be(expected);
    }

    [Fact]
    public void ShowStackTotals_NamesTheSumOverEachStack_WithRoomAboveTheTallest()
    {
        // Arrange
        var options = CreateChartOptions<ChartPoint>(yAxisTitle: "Completed calls", xAxisTitle: "Call length", stacked: true);

        // Act
        ShowStackTotals(options);

        // Assert
        var total = options.PlotOptions.Bar.DataLabels.Total;
        total.Enabled.Should().BeTrue();
        total.Formatter.Should().Contain("regionalFormat");
        options.Yaxis[0].Max.Should().NotBeNull("the axis ends above the tallest stack's sum");

        ShowStackTotals(options, show: false);
        options.PlotOptions.Bar.DataLabels.Total.Enabled.Should().BeFalse();
        options.Yaxis[0].Max.Should().BeNull();
    }

    [Fact]
    public void StackedChart_NamesNoSums_UnlessAsked() =>
        CreateChartOptions<ChartPoint>(yAxisTitle: "Calls", xAxisTitle: "Month", stacked: true)
            .PlotOptions?.Bar?.DataLabels?.Total.Should().BeNull();
}
