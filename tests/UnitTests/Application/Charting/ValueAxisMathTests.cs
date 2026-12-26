using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Charting;

using Xunit;

using static MultiMessengerAnalytics.Application.Charting.ValueAxisMath;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class ValueAxisMathTests
{
    [Theory]
    [InlineData(new[] { 1.0, 0.0 }, false, 0, 1)]
    [InlineData(new[] { 1.0, 1.0, 0.0 }, true, 0, 2)]
    [InlineData(new[] { 5.0, 2.0 }, false, 0, 5)]
    [InlineData(new[] { 5.0, 3.0 }, true, 0, 6)]
    [InlineData(new[] { 3.0, 5.0, 4.0 }, false, 0, 5)]
    [InlineData(new[] { -2.0, 1.0 }, false, -2, 1)]
    public void WholeNumberAxis_StepsInOnesFromZeroToThePeak_AndOneMoreForLabelsAboveColumns(
        double[] values, bool labelsAboveColumns, int min, int max)
    {
        // Act & Assert
        WholeNumberAxis(values, labelsAboveColumns).Should().Be(new WholeNumberValueAxis(min, max));
    }

    [Theory]
    [InlineData(new double[0])]
    [InlineData(new[] { 0.0, 0.0 })]
    [InlineData(new[] { 0.5, 1.0 })]
    [InlineData(new[] { 6.0, 1.0 })]
    [InlineData(new[] { -3.0, 3.0 })]
    public void WholeNumberAxis_LeavesFractionsWideSpansAndOnlyZerosToApexCharts(double[] values)
    {
        // Act & Assert
        WholeNumberAxis(values, labelsAboveColumns: false).Should().BeNull();
    }

    [Theory]
    [InlineData(12_911, 15_000, 5)]
    [InlineData(4_000, 4_000, 4)]
    [InlineData(22_800, 25_000, 5)]
    [InlineData(3_150, 4_000, 4)]
    [InlineData(3, 4, 4)]
    [InlineData(1, 4, 4)]
    [InlineData(0, 4, 4)]
    public void RoundCountAxis_TakesFourOrFiveWholeRoundSteps_EndingClosestAboveTheHighest(double highest, double max, int steps)
    {
        // Act
        var axis = RoundCountAxis(highest);

        // Assert
        axis.Should().Be(new RoundValueAxis(max, steps, Decimals: 0));
    }

    [Theory]
    [InlineData(688, 1971, 800, 2000, 4)]
    [InlineData(3972, 12900, 4000, 16000, 4)]
    [InlineData(19000, 48000, 20000, 50000, 5)]
    [InlineData(0, 0, 4, 4, 4)]
    public void RoundCountAxes_GiveBothAxesTheSameNumberOfRoundSteps(
        double highestFirst, double highestSecond, double firstMax, double secondMax, int steps)
    {
        // Act
        var (first, second) = RoundCountAxes(highestFirst, highestSecond);

        // Assert
        first.Should().Be(new RoundValueAxis(firstMax, steps, Decimals: 0));
        second.Should().Be(new RoundValueAxis(secondMax, steps, Decimals: 0));
    }

    [Theory]
    [InlineData(new[] { 0.236, 0.109, 0.027 }, 0.25, 2)]
    [InlineData(new[] { 0.25 }, 0.25, 2)]
    [InlineData(new[] { 2.4, 0.3 }, 2.5, 1)]
    [InlineData(new[] { 0.022, 0.004 }, 0.025, 3)]
    [InlineData(new[] { 0.9, 0.3 }, 1.0, 1)]
    [InlineData(new[] { 0.14 }, 0.25, 2)]
    [InlineData(new[] { 0.12 }, 0.125, 3)]
    [InlineData(new[] { 3.9, 2.5 }, 5.0, 0)]
    [InlineData(new[] { 4.0, 3.0, 2.0 }, 5.0, 0)]
    public void RoundFractionalAxis_TakesFiveRoundStepsFromZero_WithTheStepsDecimals(double[] values, double max, int decimals)
    {
        // Act
        var axis = RoundFractionalAxis(values);

        // Assert
        axis.Should().Be(new RoundValueAxis(max, 5, decimals));
    }

    [Theory]
    [InlineData(new double[0])]
    [InlineData(new[] { 0.0, 0.0 })]
    [InlineData(new[] { 6.2, 3.2 })]
    [InlineData(new[] { -0.2, 0.4 })]
    public void RoundFractionalAxis_LeavesEmptyNegativeAndLargerValuesToApexCharts(double[] values)
    {
        // Act & Assert
        RoundFractionalAxis(values).Should().BeNull();
    }

    [Theory]
    [InlineData(new[] { 118.0, 50.0 }, 1, 120.0, 4)]
    [InlineData(new[] { 212.0, 90.0 }, 1, 240.0, 4)]
    [InlineData(new[] { 40.0 }, 1, 40.0, 4)]
    [InlineData(new[] { 5400.0 }, 1, 5400.0, 6)]
    [InlineData(new[] { 3.0, 1.0 }, 60, 3.0, 3)]
    [InlineData(new[] { 0.0, 1.0 }, 60, 1.0, 1)]
    public void RoundDurationAxis_StepsByARoundSpanOfTime_InTheValuesOwnUnit(
        double[] values, int secondsPerUnit, double max, int steps)
    {
        // Act
        var axis = RoundDurationAxis(values, secondsPerUnit);

        // Assert
        axis.Should().Be(new RoundValueAxis(max, steps, 0));
    }

    [Theory]
    [InlineData(new double[0])]
    [InlineData(new[] { 0.0, 0.0 })]
    [InlineData(new[] { -5.0, 30.0 })]
    public void RoundDurationAxis_LeavesEmptyAndNegativeValuesToApexCharts(double[] values)
    {
        // Act & Assert
        RoundDurationAxis(values, 1).Should().BeNull();
    }

    [Fact]
    public void OutlierAxisCap_IsTheRoundedNinetyFifthPercentile_WhenAPeakTowersOverIt()
    {
        // Arrange — nineteen ordinary medians and one month where a reply took six hours.
        var values = Enumerable.Range(1, 19).Select(value => (double)value).Append(371.1);

        // Act
        var cap = OutlierAxisCap(values);

        // Assert
        cap.Should().Be(new RoundValueAxis(20, 4, 0));
    }

    [Theory]
    [InlineData(10.5, 50, 12)]
    [InlineData(45.1, 158, 50)]
    [InlineData(2.4, 12, 2.5)]
    public void FullPeriodsAxisCap_EndsAtTheFullPeriodsRoundedTop_WhenAFadedOneRisesAboveIt(double fullTop, double fadedPeak, double expectedCap)
    {
        // Arrange
        (double, bool)[] values = [(fullTop / 2, false), (fullTop, false), (fadedPeak, true), (0, true)];

        // Act
        var cap = FullPeriodsAxisCap(values);

        // Assert
        cap?.Max.Should().Be(expectedCap);
    }

    [Fact]
    public void FullPeriodsAxisCap_IsNone_WhileNoFadedPeriodRisesAboveTheFullOnes_OrNoneIsFull()
    {
        // Act & Assert
        FullPeriodsAxisCap([(10.5, false), (12, true)]).Should().BeNull("the faded value stays under the axis top");
        FullPeriodsAxisCap([(3, true), (50, true)]).Should().BeNull("without a full period nothing sets the axis instead");
        FullPeriodsAxisCap([]).Should().BeNull();
    }

    [Theory]
    [InlineData(0.31, 0.35, 7, 2)]
    [InlineData(2.2, 2.5, 5, 1)]
    [InlineData(3.1, 3.5, 7, 1)]
    [InlineData(7.3, 8, 4, 0)]
    [InlineData(26.2, 30, 6, 0)]
    [InlineData(30, 30, 6, 0)]
    [InlineData(75, 80, 4, 0)]
    [InlineData(140, 140, 7, 0)]
    [InlineData(720, 800, 4, 0)]
    public void OutlierAxisCap_EndsOnARoundTick_CloseAboveTheRest(double percentile, double max, int steps, int decimals)
    {
        // Arrange — the 95th percentile of twenty values is the nineteenth.
        var values = Enumerable.Repeat(percentile, 19).Append(percentile * 100);

        // Act
        var cap = OutlierAxisCap(values);

        // Assert
        cap.Should().Be(new RoundValueAxis(max, steps, decimals));
    }

    [Fact]
    public void OutlierAxisCap_LeavesTheAxisWhole_WithoutAFlatteningPeak()
    {
        // Arrange
        var even = Enumerable.Range(1, 20).Select(value => (double)value);
        var mildPeak = Enumerable.Repeat(10d, 19).Append(19);
        var tooFew = new[] { 1d, 2, 3, 500 };
        var allZero = Enumerable.Repeat(0d, 20);

        // Act & Assert
        OutlierAxisCap(even).Should().BeNull();
        OutlierAxisCap(mildPeak).Should().BeNull("a peak under two caps high still leaves the rest readable");
        OutlierAxisCap(tooFew).Should().BeNull("a percentile of four values means nothing");
        OutlierAxisCap(allZero).Should().BeNull();
    }
}
