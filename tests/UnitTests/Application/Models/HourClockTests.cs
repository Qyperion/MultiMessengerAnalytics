using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class HourClockTests
{
    [Fact]
    public void SharesOf_AScope_AreItsPercentsPerClockHour()
    {
        // Arrange
        var stats = Analyses.Private();

        // Act
        var shares = HourClock.SharesOf(stats.WholeDialogStatistics.DateStatistics);

        // Assert
        shares.Should().HaveCount(HourClock.Hours);
        shares.Sum().Should().BeApproximately(100, 1e-9);
        shares.Should().OnlyContain(share => share >= 0);
    }

    [Fact]
    public void SharesOf_AScopeWithoutMessages_AreZeros_AndTheClockHasNothingToDraw()
    {
        // Arrange
        var silent = new DateStatistics(new MessagesCache([]), DayBoundary.Default);

        // Act
        var clock = new HourClock([new HourClockSeries("Ann", "#111111", HourClock.SharesOf(silent))], Lines: []);

        // Assert
        clock.Bars[0].Shares.Should().HaveCount(HourClock.Hours).And.OnlyContain(share => share == 0);
        clock.HasMessages.Should().BeFalse();
        clock.RingMax.Should().BePositive("the axis keeps a range");
    }

    [Theory]
    [InlineData(1.3, 0.5, 1.5)]
    [InlineData(4.3, 2.5, 5)]
    [InlineData(8.5, 5, 10)]
    [InlineData(9.63, 5, 10)]
    [InlineData(12, 4, 12)]
    [InlineData(12.4, 5, 15)]
    [InlineData(30, 10, 30)]
    [InlineData(31, 20, 40)]
    [InlineData(100, 50, 100)]
    public void Rings_ReachPastThePeak_AsTightlyAsAtMostThreeRoundSteps_Allow(double peak, double step, double max)
    {
        // Arrange
        var clock = new HourClock([Series(hour => hour == 21 ? peak : 0)], Lines: []);

        // Act
        var (ringStep, ringMax) = (clock.RingStep, clock.RingMax);

        // Assert
        ringStep.Should().Be(step);
        ringMax.Should().Be(max);
    }

    [Fact]
    public void Rings_OfTwoEquallyTightSteps_TakeTheOneWithMoreRings()
    {
        // Arrange — 2.5 and 5 both end at 5, 10 and 5 do not tie.
        var clock = new HourClock([Series(hour => hour == 21 ? 4.6 : 0)], Lines: []);

        // Act
        double step = clock.RingStep;

        // Assert
        step.Should().Be(2.5);
        (clock.RingMax / step).Should().BeLessThanOrEqualTo(3);
    }

    [Fact]
    public void RingLabels_StandAtTheHourWithTheLeastActivityOnBothSides_OfBarsAndLinesAlike()
    {
        // Arrange — the bars are quiet from 02 to 06, a line still peaks at 03.
        var bars = Series(hour => hour is >= 2 and <= 6 ? 0 : 5);
        var line = Series(hour => hour == 3 ? 9 : 1);
        var clock = new HourClock([bars], [line]);

        // Act
        int hour = clock.QuietestHourStart;

        // Assert
        hour.Should().Be(5, "04 and 05 are the first neighbours that are quiet in both series");
        clock.Peak.Should().Be(9);
    }

    private static HourClockSeries Series(Func<int, double> share) =>
        new("Ann", "#111111", [.. Enumerable.Range(0, HourClock.Hours).Select(share)]);
}
