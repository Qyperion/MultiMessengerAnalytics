using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Pages.ChannelTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.ChannelTabs;

public class ChannelContentTabTests
{
    private static readonly DateTime Start = new(2024, 1, 1, 9, 0, 0);

    [Fact]
    public void HostTreemap_ShowsOnlyTheTopFifteenHosts()
    {
        // Arrange: site1.com is linked in 17 posts, site2.com in 16… site17.com in one.
        var posts = Enumerable.Range(1, 17)
            .SelectMany(site => Enumerable.Range(0, 18 - site)
                .Select(_ => string.Create(CultureInfo.InvariantCulture, $"read https://site{site}.com/post")))
            .Select((text, index) => Post(
                (index + 1).ToString(CultureInfo.InvariantCulture), Start.AddHours(index), text: text, views: 100))
            .ToList();

        // Act
        var tab = ContentProbe.Of(new ChannelAnalysisResult("chan1", "Dev News", posts, new StatisticsConfiguration()));

        // Assert
        tab.Hosts.Should().HaveCount(StatisticsDisplayConstants.Links.TreemapTopHosts);
        tab.Hosts[0].Should().Be(new TreemapTile("site1.com", 17));
        tab.Hosts[^1].Should().Be(new TreemapTile("site15.com", 3));
        tab.Hosts.Should().OnlyContain(tile => !tile.IsRest);
        tab.Hosts.Should().BeSameAs(tab.Hosts);
    }

    [Fact]
    public void WhenOnlyTheSignatureHoldsLinks_TheEmptyCardSaysSo()
    {
        // Arrange
        List<Message> Posts(string footer) => Enumerable.Range(0, 20)
            .Select(index => Post(
                (index + 1).ToString(CultureInfo.InvariantCulture), Start.AddHours(index),
                text: string.Create(CultureInfo.InvariantCulture, $"post {index} text{footer}"), views: 100))
            .ToList();

        // Act
        var signed = ContentProbe.Of(new ChannelAnalysisResult("chan1", "Dev News", Posts("\nSubscribe: t.me/mychannel"), new StatisticsConfiguration()));
        var plain = ContentProbe.Of(new ChannelAnalysisResult("chan1", "Dev News", Posts(""), new StatisticsConfiguration()));

        // Assert
        signed.Hosts.Should().BeEmpty();
        signed.NoLinks.Should().Be("No links in this channel's posts outside its signature.");
        plain.NoLinks.Should().Be("No links in this channel's posts.");
    }

    private sealed class ContentProbe : ChannelContentTabComponent
    {
        public static ContentProbe Of(ChannelAnalysisResult statistics) => new() { Statistics = statistics };

        public IReadOnlyList<TreemapTile> Hosts => HostTiles;
        public string NoLinks => NoLinksText;
    }
}
