using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Settings;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.UnitTests.Application.Guards;

using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Settings;

public partial class StatisticsViewScaleTests
{
    [Fact]
    public void TheChartsFloor_IsNotAboveTheChartsThePagesDraw()
    {
        // Act
        var charts = SourceScan.Repository
            .Where(source => source.IsApplication && source.IsRazor)
            .Sum(source => source.Code.Count(line => Chart().IsMatch(line)));

        // Assert
        charts.Should().BeGreaterThanOrEqualTo(StatisticsViewScale.ChartsFloor);
    }

    [Fact]
    public void TheTabCounts_AreThoseOfTheChatPagesTree_DebugLeftOut()
    {
        // Arrange
        var leaves = DialogStatTabs.All.Sum(tab => Math.Max(1, tab.Children.Count));

        // Act & Assert
        StatisticsViewScale.FullChatTabs.Should().Be(leaves - 1);
        StatisticsViewScale.SimpleChatTabs.Should().Be(DialogStatTabs.SimpleView.Count).And.BeLessThan(StatisticsViewScale.FullChatTabs);
        StatisticsViewScale.FullScale.Should().StartWith($"Up to {StatisticsViewScale.FullChatTabs} tabs per chat")
            .And.Contain($"{StatisticsViewScale.ChartsFloor}+ charts");
        StatisticsViewScale.SimpleScale.Should().Be($"Up to {StatisticsViewScale.SimpleChatTabs} main tabs per chat");
    }

    [GeneratedRegex(@"<(ApexChart|SafeEChart)(?=[\s/>]|$)")]
    private static partial Regex Chart();
}
