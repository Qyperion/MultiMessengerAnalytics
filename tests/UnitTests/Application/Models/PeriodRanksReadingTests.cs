using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class PeriodRanksReadingTests
{
    [Fact]
    public void Unavailable_SaysHowManyPeriodsThereAre_UntilThereAreTwo()
    {
        PeriodRanksReading.Unavailable(Ranks(periods: 0), "the whole group").Should()
            .Be("Places need at least two periods with 50 messages or more in the whole group, and this view has none. Try another granularity above.");
        PeriodRanksReading.Unavailable(Ranks(periods: 1), "all chats together").Should().Contain("in all chats together, and this view has one.");
        PeriodRanksReading.Unavailable(Ranks(periods: 2), "the whole group").Should().BeNull();
    }

    [Fact]
    public void Of_AddsTheShadeAndTheSliderOnlyWhereTheChartHasThem()
    {
        PeriodRanksReading.Of(Ranks(periods: 3), "Lines.", "the whole group", "the members").Should().Be("Lines.");

        PeriodRanksReading.Of(Ranks(periods: 3, quiet: true), "Lines.", "the whole group", "the members").Should().Be(
            "Lines. Shaded: periods with fewer than 50 messages in the whole group — a handful of messages would order the " +
            "members at random, so they have no places.");

        PeriodRanksReading.Of(Ranks(periods: StatisticsDisplayConstants.Trends.RankedPeriodsWindow + 1), "Lines.", "all chats together", "the chats")
            .Should().EndWith("periods — drag the slider under the chart to see earlier ones.");
    }

    private static PeriodRanks Ranks(int periods, bool quiet = false) =>
        new([.. Enumerable.Range(0, periods).Select(index => $"P{index}")], [], quiet ? [(0, 0)] : []);
}
