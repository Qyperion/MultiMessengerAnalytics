using ApexCharts;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Pages.ChannelTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.ChannelTabs;

public class ChannelEngagementTabTests
{
    private static readonly DateTime Start = new(2024, 1, 1, 9, 0, 0);

    [Fact]
    public void ReactionsChart_LabelsACustomEmoji_WithItsGlyphAlone()
    {
        // Arrange
        var tab = EngagementProbe.Of(Channel(React("👍", 5), React("5368324170671202286", 3, custom: true)));

        // Act & Assert
        tab.TopReactions.Select(point => point.X).Should().Equal("👍", ReactionLabel.CustomEmojiGlyph);
    }

    [Fact]
    public void ReactionsChart_DrawsItsEmojiAxisAtTheEmojiLabelSize()
    {
        // Act
        var tab = EngagementProbe.Of(Channel(React("👍", 5)));

        // Assert
        tab.Options.Xaxis.Labels.Style.Should().BeOfType<AxisLabelStyle>().Which.FontSize.Should().Be("26px");
    }

    [Fact]
    public void CommentCards_AndTheCommentedStep_AreShown_OnlyWhenAPostDrewAComment()
    {
        // Arrange
        var silent = new ChannelAnalysisResult("chan1", "Dev News", [Post("1", Start, text: "post", views: 1_000, comments: 0)], new StatisticsConfiguration());
        var discussed = new ChannelAnalysisResult("chan1", "Dev News", [Post("1", Start, text: "post", views: 1_000, comments: 4)], new StatisticsConfiguration());

        // Act & Assert
        EngagementProbe.Of(silent).ShowsComments.Should().BeFalse();
        EngagementProbe.Of(discussed).ShowsComments.Should().BeTrue();
    }

    [Fact]
    public void CustomEmojiCard_IsShown_FromOneCustomEmojiReaction()
    {
        // Act
        var plain = EngagementProbe.Of(Channel(React("👍", 5)));
        var custom = EngagementProbe.Of(Channel(React("👍", 5), React("5368324170671202286", 1, custom: true)));

        // Assert
        plain.ShowsCustomEmoji.Should().BeFalse();
        custom.ShowsCustomEmoji.Should().BeTrue();
    }

    [Fact]
    public void StarReactionsCard_IsShown_FromOneStarReaction()
    {
        // Act
        var plain = EngagementProbe.Of(Channel(React("👍", 5)));
        var starred = EngagementProbe.Of(Channel(React("👍", 5), React(PostMetrics.PaidStarEmoji, 1)));

        // Assert
        plain.ShowsStarReactions.Should().BeFalse();
        starred.ShowsStarReactions.Should().BeTrue();
    }

    private static ChannelAnalysisResult Channel(params Reaction[] reactions) =>
        new("chan1", "Dev News", [Post("1", Start, text: "post", views: 1_000, reactions: reactions)], new StatisticsConfiguration());

    private sealed class EngagementProbe : ChannelEngagementTabComponent
    {
        public static EngagementProbe Of(ChannelAnalysisResult statistics) => new() { Statistics = statistics };

        public IReadOnlyList<ChartPoint> TopReactions => TopReactionsSeries;

        public ApexChartOptions<ChartPoint> Options => ReactionsOptions;

        public bool ShowsComments => HasComments;

        public bool ShowsCustomEmoji => HasCustomEmojiReactions;

        public bool ShowsStarReactions => HasStarReactions;
    }
}
