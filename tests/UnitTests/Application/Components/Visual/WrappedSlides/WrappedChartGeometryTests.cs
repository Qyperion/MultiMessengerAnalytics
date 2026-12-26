using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual.WrappedSlides;

public class WrappedChartGeometryTests
{
    [Fact]
    public void MonthColumns_StackTheSeries_AndMeasureEachColumnAgainstTheTallest()
    {
        // Arrange
        WrappedSeries[] series =
        [
            new("You", WrappedColors.Owner, [0, 10, 30]),
            new("Bob", WrappedColors.Partner, [0, 40, 50]),
        ];

        // Act
        var totals = MonthColumnsComponent.TotalsOf(series);
        var heights = MonthColumnsComponent.ColumnHeights(totals);

        // Assert
        totals.Should().Equal(0, 50, 80);
        heights.Should().Equal(0, 62.5, 100);
    }

    [Fact]
    public void MonthColumns_Silence_IsFramedOverTheMonthsItEmptied()
    {
        // Arrange
        var silence = new TimePeriod(new DateTime(2025, 4, 28), new DateTime(2025, 8, 9));
        int[] totals = [4, 17, 0, 43, 0, 0, 0, 20, 8, 84, 247, 158];

        // Act
        var columns = MonthColumnsComponent.SilenceColumns(silence, totals);

        // Assert
        columns.Should().Be((4, 6));
    }

    [Fact]
    public void MonthColumns_SilenceBetweenTwoMonthsWithMessages_IsFramedOverBoth()
    {
        // Arrange
        var silence = new TimePeriod(new DateTime(2025, 1, 20), new DateTime(2025, 2, 24));
        int[] totals = [12, 9, 30, 0, 0, 0, 0, 0, 0, 0, 0, 0];

        // Act
        var columns = MonthColumnsComponent.SilenceColumns(silence, totals);

        // Assert
        columns.Should().Be((0, 1));
    }

    [Theory]
    [InlineData(2025, 1, 1, 0, 2)]
    [InlineData(2025, 1, 6, 1, 0)]
    [InlineData(2025, 11, 14, 45, 4)]
    [InlineData(2025, 12, 31, 52, 2)]
    public void YearCalendar_PutsADayInItsWeekColumnAndWeekdayRow(int year, int month, int day, int column, int row)
    {
        // Act
        var cell = YearCalendarComponent.CellOf(new DateTime(year, month, day));

        // Assert
        cell.Should().Be(new YearCalendarComponent.CalendarCell(column, row));
    }

    [Theory]
    [InlineData(2025, 53)]
    [InlineData(2012, 54)]
    public void YearCalendar_HasAColumnForEveryWeekTheYearTouches(int year, int columns) =>
        YearCalendarComponent.ColumnCount(year).Should().Be(columns);

    [Fact]
    public void YearCalendar_Shades_SpreadOverTheQuartersOfTheDaysWithMessages()
    {
        // Arrange
        int[] dayMessages = [8, 1, 7, 2, 6, 3, 5, 4];

        // Act
        var thresholds = YearCalendarComponent.LevelThresholds(dayMessages);
        var levels = Enumerable.Range(1, 8).Select(messages => YearCalendarComponent.Level(messages, thresholds));

        // Assert
        thresholds.Should().Equal(2, 4, 6);
        levels.Should().Equal(1, 1, 2, 2, 3, 3, 4, 4);
    }

    [Fact]
    public void YearCalendar_OneDayWithMessages_TakesTheFirstShade()
    {
        // Act
        var thresholds = YearCalendarComponent.LevelThresholds([61]);

        // Assert
        YearCalendarComponent.Level(61, thresholds).Should().Be(1);
    }

    [Fact]
    public void DayClock_SectorReachesTheOuterRingForTheBusiestHour_AndStaysAStubForAnEmptyOne()
    {
        // Assert
        DayClockComponent.RadiusOf(38, 38).Should().Be(DayClockComponent.OuterRadius);
        DayClockComponent.RadiusOf(19, 38).Should().Be((DayClockComponent.InnerRadius + DayClockComponent.OuterRadius) / 2);
        DayClockComponent.RadiusOf(0, 38).Should().BeInRange(DayClockComponent.InnerRadius, DayClockComponent.InnerRadius + 10);
    }

    [Fact]
    public void DayClock_AsShares_MeasuresEachHourByItsSeriesOwnMessages()
    {
        // Act
        var counts = DayClockComponent.MeasuresOf([30, 10, 0], asShares: false);
        var shares = DayClockComponent.MeasuresOf([30, 10, 0], asShares: true);
        var silent = DayClockComponent.MeasuresOf([0, 0], asShares: true);

        // Assert
        counts.Should().Equal(30, 10, 0);
        shares.Should().Equal(0.75, 0.25, 0);
        silent.Should().Equal(0, 0);
    }

    [Fact]
    public void DayClock_TwoSeries_ShareEachHourSideBySide_WithinItsSlot()
    {
        // Arrange
        double slot = 2 * Math.PI / 24;

        // Act
        var first = DayClockComponent.AnglesOf(12, 0, 2);
        var second = DayClockComponent.AnglesOf(12, 1, 2);

        // Assert
        first.Start.Should().BeGreaterThan(12 * slot);
        first.End.Should().BeLessThan(second.Start);
        second.End.Should().BeLessThan(13 * slot);
        (first.End - first.Start).Should().BeApproximately(second.End - second.Start, 1e-9);
    }

    [Fact]
    public void DayClock_PutsMidnightAtTheTop_AndSixInTheMorningOnTheRight()
    {
        // Act
        var midnight = DayClockComponent.PointAt(0, 100);
        var six = DayClockComponent.PointAt(Math.PI / 2, 100);

        // Assert
        midnight.X.Should().BeApproximately(0, 1e-9);
        midnight.Y.Should().BeApproximately(-100, 1e-9);
        six.X.Should().BeApproximately(100, 1e-9);
        six.Y.Should().BeApproximately(0, 1e-9);
    }

    [Theory]
    [InlineData(235, 346, 40.4475, 59.5525)]
    [InlineData(0, 5, 0, 100)]
    [InlineData(0, 0, 50, 50)]
    public void SplitBar_SharesTheBarByValue(double left, double right, double leftShare, double rightShare)
    {
        // Act
        var shares = SplitBarComponent.Shares(left, right);

        // Assert
        shares.Left.Should().BeApproximately(leftShare, 0.001);
        shares.Right.Should().BeApproximately(rightShare, 0.001);
    }

    [Fact]
    public void DuelBar_SeparateBars_MeasureAgainstTheLargerSide()
    {
        // Act
        var widths = DuelBarComponent.Widths(72, 282);
        var withZero = DuelBarComponent.Widths(0, 10);

        // Assert
        widths.Left.Should().BeApproximately(25.53, 0.01);
        widths.Right.Should().Be(100);
        withZero.Should().Be((0.0, 100.0));
    }

    [Theory]
    [InlineData(18, 18, 90)]
    [InlineData(9, 18, 60)]
    [InlineData(0, 0, 30)]
    public void WordBars_EveryBarFitsItsLabel_AndTheCountsShareTheRest(int count, int max, double width) =>
        WordBarsComponent.BarWidth(count, max).Should().Be(width);

    [Fact]
    public void DayLine_PlacesTheConversationOnTheDay()
    {
        // Act
        var span = DayLineComponent.Span(
            new DateTime(2025, 11, 14, 11, 24, 0), new DateTime(2025, 11, 14, 15, 24, 0), TimeSpan.Zero);

        // Assert
        span.Left.Should().BeApproximately(47.5, 0.001);
        span.Width.Should().BeApproximately(16.667, 0.001);
    }

    [Fact]
    public void DayLine_ConversationPastTheDaysEnd_StopsThere()
    {
        // Act
        var span = DayLineComponent.Span(
            new DateTime(2025, 12, 25, 22, 0, 0), new DateTime(2025, 12, 26, 2, 0, 0), TimeSpan.Zero);

        // Assert
        span.Left.Should().BeApproximately(91.667, 0.001);
        span.Width.Should().BeApproximately(8.333, 0.001);
    }

    [Fact]
    public void DayLine_DayFromTheBoundary_PutsTheNightAfterMidnightAtItsEnd()
    {
        // Act
        var span = DayLineComponent.Span(
            new DateTime(2025, 12, 26, 2, 0, 0), new DateTime(2025, 12, 26, 3, 0, 0), TimeSpan.FromHours(4));

        // Assert
        span.Left.Should().BeApproximately(91.667, 0.001);
        span.Width.Should().BeApproximately(4.167, 0.001);
    }

    [Fact]
    public void DotAxis_DotsTooCloseToSitSideBySide_StackInLanes()
    {
        // Arrange
        WrappedDot[] dots =
        [
            new(TimeSpan.FromMinutes(2), WrappedColors.Owner),
            new(TimeSpan.Zero, WrappedColors.Partner),
            new(TimeSpan.FromMinutes(1), WrappedColors.Partner),
            new(TimeSpan.FromHours(2), WrappedColors.Owner),
        ];

        // Act
        var placed = DotAxisComponent.Place(dots, TimeSpan.FromHours(4));

        // Assert
        placed.Select(dot => dot.Lane).Should().Equal(0, 1, 2, 0);
        placed[^1].Left.Should().Be(50);
    }

    [Theory]
    [InlineData(1, 40)]
    [InlineData(5, 112)]
    [InlineData(40, DotAxisComponent.MaxAxisPixels)]
    public void DotAxis_GrowsALaneAtATime_UpToItsMaxHeight(int lanes, double height) =>
        DotAxisComponent.AxisHeight(lanes).Should().BeApproximately(height, 0.001);

    [Fact]
    public void DotAxis_WithSmallerDots_FitsMoreOfThemInALane_AndIsLower()
    {
        // Arrange
        WrappedDot[] dots = [.. Enumerable.Range(0, 4).Select(index => new WrappedDot(TimeSpan.FromMinutes(3 * index), WrappedColors.Owner))];

        // Act
        var lanes = DotAxisComponent.Place(dots, TimeSpan.FromHours(4)).Select(dot => dot.Lane);
        var lanesOfSmallDots = DotAxisComponent.Place(dots, TimeSpan.FromHours(4), dotPixels: 12).Select(dot => dot.Lane);

        // Assert
        lanes.Should().Equal(0, 1, 0, 1);
        lanesOfSmallDots.Should().Equal(0, 0, 0, 0);
        DotAxisComponent.AxisHeight(5, dotPixels: 12).Should().Be(92);
    }

    [Fact]
    public void DotAxis_PastItsMaxHeight_ClosesTheLanesUp()
    {
        // Act
        double pitch = DotAxisComponent.LanePitch(40);

        // Assert
        pitch.Should().BeLessThan(DotAxisComponent.LanePitch(5));
        pitch.Should().BeGreaterThan(0);
    }

    [Fact]
    public void HourTicks_NightFromMidnight_TicksEveryHourUpToTheBoundary()
    {
        // Act
        var ticks = HourTicksComponent.TicksOf(TimeSpan.Zero, TimeSpan.FromHours(4), 1);

        // Assert
        ticks.Select(tick => tick.Label).Should().Equal("00:00", "01:00", "02:00", "03:00", "04:00");
        ticks.Select(tick => tick.Left).Should().Equal(0, 25, 50, 75, 100);
    }

    [Fact]
    public void HourTicks_DayFromTheBoundary_RunsPastMidnightToTheNextBoundary()
    {
        // Act
        var ticks = HourTicksComponent.TicksOf(TimeSpan.FromHours(4), TimeSpan.FromDays(1), 4);

        // Assert
        ticks.Select(tick => tick.Label).Should().Equal("04:00", "08:00", "12:00", "16:00", "20:00", "00:00", "04:00");
        ticks[^1].Left.Should().Be(100);
    }

    [Fact]
    public void PhotoDay_PhotoPastMidnight_LandsNearTheEndOfTheDayBefore()
    {
        // Arrange
        var day = new DateTime(2025, 8, 13);
        var dayStart = TimeSpan.FromHours(4);
        WrappedDot[] dots =
        [
            new(PhotoDaySlideComponent.SinceDayStart(new DateTime(2025, 8, 13, 19, 29, 0), day, dayStart), WrappedColors.Owner),
            new(PhotoDaySlideComponent.SinceDayStart(new DateTime(2025, 8, 14, 2, 0, 0), day, dayStart), WrappedColors.Partner),
        ];

        // Act
        var placed = DotAxisComponent.Place(dots, TimeSpan.FromDays(1));

        // Assert
        placed[0].Left.Should().BeApproximately(64.514, 0.001);
        placed[1].Left.Should().BeApproximately(91.667, 0.001);
    }

    [Theory]
    [InlineData(247, 100, 300)]
    [InlineData(7, 2, 8)]
    [InlineData(4822, 2000, 6000)]
    [InlineData(0, 1, 1)]
    public void YearLines_ScaleRises_InAtMostFourRoundSteps(int max, int step, int top) =>
        YearLinesComponent.Scale(max).Should().Be((step, top));

    [Fact]
    public void YearLines_RunOverTheMonthsTheDataReaches_NotToZeroBesideThem()
    {
        // Arrange — the chat began on 10 June, the next year's data ends on 5 March.
        int[] months = [4, 0, 8, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        int[] monthsBefore = [0, 0, 0, 0, 0, 2, 3, 0, 5, 6, 7, 8];
        var current = WrappedYearLine.Of("2025", WrappedColors.Peak, months, coveredFrom: null, coveredTo: new DateTime(2025, 3, 5));
        var previous = WrappedYearLine.Of("2024", WrappedColors.Faint, monthsBefore, new DateTime(2024, 6, 10), coveredTo: null);

        // Act
        var lines = new YearLinesProbe(current, previous);

        // Assert
        current.Months.Should().Equal(4, 0, 8, null, null, null, null, null, null, null, null, null);
        previous.Months.Should().Equal(null, null, null, null, null, 2, 3, 0, 5, 6, 7, 8);
        lines.PointCounts.Should().Equal(3, 7);
        lines.Paths.Select(path => path.Count(command => command is 'M' or 'L')).Should().Equal(3, 7);
        lines.Paths.Should().AllSatisfy(path => path.Should().StartWith("M"));
    }

    [Fact]
    public void YearLines_OfAWholeYear_KeepEveryMonth() =>
        WrappedYearLine.Of("2025", WrappedColors.Peak, new int[12], coveredFrom: null, coveredTo: null)
            .Months.Should().HaveCount(12).And.OnlyContain(month => month == 0);

    [Theory]
    [InlineData("2025-12-25", "25 – 26 December")]
    [InlineData("2025-01-31", "31 January – 1 February")]
    public void NightLabel_NamesTheEveningAndTheDatePastMidnight(string day, string label) =>
        LateNightSlideComponent.NightLabel(DateTime.Parse(day, System.Globalization.CultureInfo.InvariantCulture)).Should().Be(label);

    [Theory]
    [InlineData(0, "--wr-order: 2;")]
    [InlineData(3, "--wr-order: 5;")]
    public void RowOrder_TheFirstRowRisesWithTheVisual_TheNextOnesAStepLaterEach(int index, string style) =>
        WrappedCss.RowOrder(index).Should().Be(style);

    [Fact]
    public void Stagger_DelaysEachItemOfARow_FromTheRowsStep() =>
        WrappedCss.Stagger(3, 2).Should().Be("animation-delay: calc(3 * var(--wr-step) + 2 * 60ms);");

    [Fact]
    public void FractionalStyles_UseCssDecimalPoints()
    {
        using var culture = CultureScope.Use("uk-UA");

        new DotAxisProbe().Style.Should().Be("left: 12.5%; top: calc(50% + -6.5px); background: #123456;");
        new MonthColumnsProbe().Style.Should().Be("bottom: 62.5%; --wr-order: 3;");
    }

    private sealed class YearLinesProbe : YearLinesComponent
    {
        public YearLinesProbe(WrappedYearLine current, WrappedYearLine previous)
        {
            Current = current;
            Previous = previous;
            OnParametersSet();
        }

        public IEnumerable<int> PointCounts => [PointsOf(Current).Count, PointsOf(Previous).Count];

        public IEnumerable<string> Paths => [PathOf(Current), PathOf(Previous)];
    }

    private sealed class DotAxisProbe : DotAxisComponent
    {
        public DotAxisProbe()
        {
            Dots = [.. Enumerable.Repeat(new WrappedDot(TimeSpan.Zero, "#123456"), 3)];
            Length = TimeSpan.FromHours(4);
            DotPixels = 13;
            OnParametersSet();
        }

        public string Style => DotStyle(new PlacedDot(12.5, 1, "#123456"));
    }

    private sealed class MonthColumnsProbe : MonthColumnsComponent
    {
        public MonthColumnsProbe()
        {
            Series = [new("You", WrappedColors.Owner, [50, 80])];
            OnParametersSet();
        }

        public string Style => ValueStyle(0);
    }
}
