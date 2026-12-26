using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public class SummaryBasisTests
{
    private static readonly TimeZoneInfo Kyiv = TestTimeZones.Kyiv;
    private static readonly TimeZoneInfo London = TestTimeZones.System(windowsId: "GMT Standard Time", ianaId: "Europe/London");

    private static readonly ZonePeriod YearsInLondon = new(new DateOnly(2019, 9, 1), new DateOnly(2021, 6, 30), London);

    [Fact]
    public void ASummaryBuiltInOneZone_IsStillBuiltUnderThatZoneAsATimelineWithoutPeriods()
    {
        // Arrange — what a summary held before zones could have periods: the zone's id.
        var configuration = new StatisticsConfiguration();
        var summary = Summaries.Chat("1") with { SettingsHash = StatisticsSettingsHash.Compute(configuration), ZonesKey = Kyiv.Id };

        // Act & Assert
        summary.IsBuiltUnder(SummaryBasis.Of(configuration, new ZoneTimeline(Kyiv).Key)).Should().BeTrue();
    }

    [Fact]
    public void Of_ChangesWithAnyPartOfTheZoneTimeline()
    {
        // Arrange
        var configuration = new StatisticsConfiguration();
        var basis = SummaryBasis.Of(configuration, new ZoneTimeline(Kyiv, [YearsInLondon]).Key);

        // Act & Assert
        SummaryBasis.Of(configuration, new ZoneTimeline(Kyiv, [YearsInLondon]).Key).Should().Be(basis);
        SummaryBasis.Of(configuration, new ZoneTimeline(Kyiv).Key).Should().NotBe(basis);
        SummaryBasis.Of(configuration, new ZoneTimeline(London, [YearsInLondon]).Key).Should().NotBe(basis);
        SummaryBasis.Of(configuration, new ZoneTimeline(Kyiv, [YearsInLondon with { LastDay = new DateOnly(2021, 7, 1) }]).Key).Should().NotBe(basis);
        SummaryBasis.Of(configuration, new ZoneTimeline(Kyiv, [YearsInLondon with { Zone = TimeZoneInfo.Utc }]).Key).Should().NotBe(basis);
    }

    [Fact]
    public void ASummaryBuiltWithoutPeriods_NeedsRecomputing_OnceThereIsOne()
    {
        // Arrange
        var configuration = new StatisticsConfiguration();
        var summary = Summaries.Chat("1") with { SettingsHash = StatisticsSettingsHash.Compute(configuration), ZonesKey = Kyiv.Id };
        var withAPeriod = SummaryBasis.Of(configuration, new ZoneTimeline(Kyiv, [YearsInLondon]).Key);

        // Act
        var staleness = ChatSummaryStaleness.Classify(summary, withAPeriod, summary.LastMessageId, null, null);

        // Assert
        staleness.Should().Be(SummaryStaleness.NeedsRecompute);
    }
}
