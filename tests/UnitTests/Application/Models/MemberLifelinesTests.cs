using ApexCharts;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;

using Xunit;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class MemberLifelinesTests
{
    private const string Blue = "#1890ff";

    private static readonly DateTime Start = new(2024, 1, 1);

    [Fact]
    public void Of_PutsTheEarliestComerOnTop_AndKeepsTheGivenOrderOnTheSameDay()
    {
        // Act
        var lifelines = MemberLifelines.Of(
        [
            Member("Late", firstDay: 40, lastDay: 60, activeDays: 5),
            Member("Busiest", firstDay: 0, lastDay: 99, activeDays: 50),
            Member("Quieter", firstDay: 0, lastDay: 10, activeDays: 2),
        ]);

        // Assert
        lifelines.Lines.Select(line => line.Name).Should().Equal("Busiest", "Quieter", "Late");
    }

    [Fact]
    public void Of_TheFill_StandsForTheShareOfTheDaysFromTheFirstToTheLast_NotForTheirNumber()
    {
        // Act
        var lifelines = MemberLifelines.Of(
        [
            Member("Daily", firstDay: 0, lastDay: 9, activeDays: 10),
            Member("Half", firstDay: 0, lastDay: 9, activeDays: 5),
            Member("HalfOfLonger", firstDay: 0, lastDay: 99, activeDays: 50),
            Member("OneDay", firstDay: 3, lastDay: 3, activeDays: 1),
        ]);

        // Assert
        string half = lifelines.Lines[1].Fill;
        half.Should().NotBe(Blue);
        lifelines.Lines.Select(line => line.Fill).Should().Equal(Blue, half, half, Blue);
    }

    [Fact]
    public void Of_TheFill_IsTheMembersColorAtFullDensity_AndPalerBelowIt_ButNeverWhite()
    {
        // Act
        var lifelines = MemberLifelines.Of(
        [
            Member("Daily", firstDay: 0, lastDay: 99, activeDays: 100),
            Member("Half", firstDay: 0, lastDay: 99, activeDays: 50),
            Member("Rare", firstDay: 0, lastDay: 99, activeDays: 1),
        ]);

        // Assert
        var luminance = lifelines.Lines.Select(line => HexColor.Parse(line.Fill).RelativeLuminance).ToList();
        lifelines.Lines[0].Fill.Should().Be(Blue);
        luminance.Should().BeInAscendingOrder();
        luminance[^1].Should().BeLessThan(HexColor.Parse("#ffffff").RelativeLuminance);
    }

    [Fact]
    public void Of_ABar_EndsWithItsLastDay_UnlessThatIsTooShortToSee()
    {
        // Act
        var lifelines = MemberLifelines.Of(
        [
            Member("Long", firstDay: 0, lastDay: 999, activeDays: 500),
            Member("OneDay", firstDay: 100, lastDay: 100, activeDays: 1),
        ]);

        // Assert
        lifelines.Lines[0].DrawnTo.Should().Be(Start.AddDays(1000));
        var narrowest = TimeSpan.FromDays(1000 * MemberLifelines.NarrowestSpanShare);
        lifelines.Lines[1].DrawnTo.Should().Be(Start.AddDays(100) + narrowest);
        lifelines.Lines[1].LastDay.Should().Be(Start.AddDays(100), "the tooltip still names the real day");
    }

    [Fact]
    public void Of_NoMembers_IsEmpty()
    {
        // Act & Assert
        MemberLifelines.Of([]).Should().BeSameAs(MemberLifelines.Empty);
    }

    [Fact]
    public void Rows_DrawEachMemberInTheirFill_WithoutALegend_AndATooltipOfDaysAndMessages()
    {
        // Arrange
        var lifelines = MemberLifelines.Of(
        [
            Member("Ann", firstDay: 0, lastDay: 9, activeDays: 5),
            Member("Bob", firstDay: 3, lastDay: 3, activeDays: 1),
        ]);

        // Act
        var rows = TimelineRows.Of(lifelines);

        // Assert
        rows.Legend.Should().BeEmpty();
        rows.Rows.Select(row => row.Color).Should().Equal(lifelines.Lines.Select(line => line.Fill));
        rows.Rows.Select(row => row.DrawnTo).Should().Equal(lifelines.Lines.Select(line => line.DrawnTo));
        rows.Rows[0].TooltipLines.Should().HaveCount(3);
        rows.Rows[0].TooltipLines[1].Should().Contain(" – ");
        rows.Rows[0].TooltipLines[2].Should().Be("15 messages · 5 active days");
        rows.Rows[1].TooltipLines[1].Should().NotContain(" – ");
    }

    [Fact]
    public void TimelineRows_AreHorizontalBarsOverAUtcTimeAxis_WithARowOfTooltipLinesPerBar()
    {
        // Act
        var options = CreateTimelineRowsOptions<TimelineRow>([["Ann <b>", "01.01.2024 – 05.01.2024"], ["Bob", "02.01.2024"]]);

        // Assert
        options.PlotOptions.Bar.Horizontal.Should().BeTrue();
        options.Xaxis.Type.Should().Be(XAxisType.Datetime);
        options.Xaxis.Labels.DatetimeUTC.Should().BeTrue();
        options.Legend.Show.Should().BeFalse();
        options.Yaxis[0].Labels.Formatter.Should().Contain($"chars.length <= {TimelineRowNameMaxChars}").And.Contain("'…'");
        options.Tooltip.Custom.Should().ContainSingle().Which.Should()
            .Contain("Ann \\u0026lt;b\\u0026gt;", "a name is user text and the tooltip is HTML").And.Contain("02.01.2024");
    }

    [Fact]
    public void TimelineRows_GrowWithTheirRows_AndPlaceAWallClockDayAsUtc()
    {
        // Act & Assert
        (TimelineRowsHeight(20) - TimelineRowsHeight(10)).Should().Be(TimelineRowsHeight(11) - TimelineRowsHeight(1));
        ChartTime.ExactAxisMs(new DateTime(1970, 1, 2, 0, 0, 0, DateTimeKind.Local)).Should().Be(86_400_000m);
    }

    private static MemberLifelineSource Member(string name, int firstDay, int lastDay, int activeDays) =>
        new(name, Start.AddDays(firstDay), Start.AddDays(lastDay), activeDays, Messages: activeDays * 3, Blue);
}
