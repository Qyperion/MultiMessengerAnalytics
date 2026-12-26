using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.ChannelTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.ChannelTabs;

public class ChannelOverviewTabTests
{
    private static readonly DateTime Start = new(2024, 1, 1, 9, 0, 0);

    [Fact]
    public void ViewsDistribution_LabelsEachBandByItsBounds_StartingUnderTheFirstStep()
    {
        // Arrange
        var tab = OverviewProbe.Of(Channel(10, 50, 5_000));

        // Act & Assert
        tab.ViewsDistribution.Select(point => point.X).Should()
            .Equal("<100", "100 – 200", "200 – 500", "500 – 1K", "1K – 2K", "2K – 5K", "5K – 10K");
        tab.ViewsDistribution.Select(point => point.Y).Should().Equal(2, 0, 0, 0, 0, 0, 1);
    }

    [Fact]
    public void ViewsDistribution_OfAWidelyReadChannel_StartsAtItsLowestBandWithAPost()
    {
        // Act
        var tab = OverviewProbe.Of(Channel(1_500, 2_000_000));

        // Assert
        tab.ViewsDistribution.Should().HaveCount(11);
        tab.ViewsDistribution[0].X.Should().Be("1K – 2K");
        tab.ViewsDistribution[^1].X.Should().Be("2M – 5M");
    }

    [Fact]
    public void ARepassedTab_DropsWhatItDerivedFromTheAnalysisBefore()
    {
        // Arrange
        var tab = OverviewProbe.Of(Channel(10, 50, 5_000));
        tab.ViewsDistribution.Should().HaveCount(7);

        // Act
        tab.Show(Channel(1_500, 2_000_000));

        // Assert
        tab.ViewsDistribution.Should().HaveCount(11);
    }

    [Fact]
    public void Thresholds_AreTheOnesTheAnalysisWasComputedWith()
    {
        // Arrange
        var configuration = new StatisticsConfiguration { ErrWindowPosts = 7, MinViewsForRateMetrics = 250 };
        var tab = OverviewProbe.Of(new ChannelAnalysisResult("chan1", "Dev News", [Post("1", Start, text: "post", views: 300)], configuration));

        // Act & Assert
        tab.ErrWindow.Should().Be(7);
        tab.ViewFloor.Should().Be("posts with at least 250 views");
    }

    [Theory]
    [InlineData(0, "—")]
    [InlineData(950, "950")]
    public void Subscribers_AreADash_WhereTheMessengerDoesNotTellThem(int told, string expected)
    {
        // Act
        var tab = OverviewProbe.Of(new ChannelAnalysisResult(
            "chan1", "Dev News", [Post("1", Start, text: "post", views: 300)], new StatisticsConfiguration(), subscribersCount: told));

        // Assert
        tab.Subscribers.Should().Be(expected);
    }

    private static ChannelAnalysisResult Channel(params int[] views) =>
        new("chan1", "Dev News", views.Select((count, index) => Post($"{index + 1}", Start.AddHours(index), text: "post", views: count)).ToList(), new StatisticsConfiguration());

    private sealed class OverviewProbe : ChannelOverviewTabComponent
    {
        public static OverviewProbe Of(ChannelAnalysisResult statistics)
        {
            var probe = new OverviewProbe { AppState = new ScopedAppState() };
            probe.Show(statistics);
            return probe;
        }

        public void Show(ChannelAnalysisResult statistics)
        {
            Statistics = statistics;
            OnParametersSet();
        }

        public IReadOnlyList<ChartPoint> ViewsDistribution => ViewsDistributionSeries;

        public string Subscribers => SubscribersValue;

        public int ErrWindow => ErrWindowPosts;

        public string ViewFloor => PostsAboveViewFloor;
    }
}
