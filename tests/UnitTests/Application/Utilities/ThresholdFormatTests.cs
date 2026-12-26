using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class ThresholdFormatTests : IDisposable
{
    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    [Theory]
    [InlineData(60, "1 h")]
    [InlineData(360, "6 h")]
    [InlineData(45, "45 min")]
    [InlineData(90, "1 h 30 min")]
    public void Duration_NamesHoursAndMinutes(int minutes, string expected) =>
        ThresholdFormat.Duration(TimeSpan.FromMinutes(minutes)).Should().Be(expected);

    [Theory]
    [InlineData(3569, "59 min")]
    [InlineData(3570, "1 h")]
    [InlineData(3571, "1 h")]
    [InlineData(3630, "1 h")]
    [InlineData(-149, "−2 min")]
    [InlineData(-150, "−2 min")]
    [InlineData(-151, "−3 min")]
    public void Duration_RoundsMidpointsToEvenMinutes(int seconds, string expected) =>
        ThresholdFormat.Duration(TimeSpan.FromSeconds(seconds)).Should().Be(expected);

    [Fact]
    public void DayStart_IsTheStartHourOnTheClock() =>
        ThresholdFormat.DayStart(new DayBoundary(4)).Should().Be("04:00");

    [Fact]
    public void CharacterLimits_NameTheMicroAndLongThresholds()
    {
        var configuration = new StatisticsConfiguration();

        ThresholdFormat.MicroUnder(configuration).Should().Be("<5 chars");
        ThresholdFormat.LongFrom(configuration).Should().Be("≥200 chars");
    }

    [Fact]
    public void CharacterLimits_GroupThousandsLikeEveryOtherNumber()
    {
        var configuration = new StatisticsConfiguration { MicroMessageMaxLength = 1_000, LongMessageMinLength = 2_500 };

        ThresholdFormat.MicroUnder(configuration).Should().Be("<1,000 chars");
        ThresholdFormat.LongFrom(configuration).Should().Be("≥2,500 chars");
    }
}
