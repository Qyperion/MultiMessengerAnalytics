using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class YearMonthActivityTests
{
    private const string Blue = "#1890ff";
    private const string Green = "#52c41a";

    private static readonly YearMonthRow Started = new(2022, Blue, [null, null, null, null, 4, 0, 10, 0, 0, 0, 0, 6], "from 25 May");
    private static readonly YearMonthRow Whole = new(2023, Green, [20, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0], PartialNote: null);

    private static readonly YearMonthActivity Activity = new([Started, Whole]);

    [Fact]
    public void Totals_AddUpTheMonthsShown_AndCountAMonthOutsideTheHistoryAsNothing()
    {
        // Act & Assert
        Started.Total.Should().Be(20);
        Whole.Total.Should().Be(21);
        Activity.MonthTotals.Should().Equal(20, 0, 0, 0, 5, 0, 10, 0, 0, 0, 0, 6);
        Activity.BusiestMonth.Should().Be(20);
    }

    [Fact]
    public void CellColor_IsTheYearsOwn_AtTheBusiestMonthOfTheWholeChart()
    {
        // Act & Assert
        Activity.CellColor(Whole, 20).Should().Be(Green);
    }

    [Fact]
    public void CellColor_FadesAgainstTheBusiestMonthOfEveryYear_NotOfItsOwnRow()
    {
        // Arrange: ten is the busiest month of 2022 and half of the chart's busiest.
        var ownBusiest = HexColor.Parse(Activity.CellColor(Started, 10));
        var sameCountInAnotherYear = HexColor.Parse(Activity.CellColor(Whole, 10));

        // Act & Assert
        ownBusiest.Should().NotBe(HexColor.Parse(Blue), "a row is not shaded on a scale of its own");
        ownBusiest.RelativeLuminance.Should().BeGreaterThan(HexColor.Parse(Blue).RelativeLuminance);
        sameCountInAnotherYear.Hue.Should().BeApproximately(HexColor.Parse(Green).Hue!.Value, 2, "a cell keeps its year's hue");
    }

    [Fact]
    public void CellColor_OfASilentMonth_IsPalestButNotWhite()
    {
        // Act
        var silent = HexColor.Parse(Activity.CellColor(Started, 0));

        // Assert
        silent.Should().NotBe(HexColor.Parse("#ffffff"), "a month outside the history is the blank one");
        silent.RelativeLuminance.Should().BeGreaterThan(HexColor.Parse(Activity.CellColor(Started, 1)).RelativeLuminance - 0.001);
    }

    [Fact]
    public void AChartWithoutAnyShownMonth_HasNothingToDraw()
    {
        // Act & Assert
        YearMonthActivity.Empty.HasMonths.Should().BeFalse();
        YearMonthActivity.Empty.BusiestMonth.Should().Be(0);
        new YearMonthActivity([new YearMonthRow(2024, Blue, new int?[12], null)]).HasMonths.Should().BeFalse();
        Activity.HasMonths.Should().BeTrue();
    }
}
