using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Pages.ChannelTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.ChannelTabs;

public class ChannelHighlightsTabTests
{
    private static readonly DateTime Start = new(2024, 1, 1, 9, 0, 0);

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void TopEmojiCard_ShowsFromThreeUses(int uses, bool shown)
    {
        // Arrange
        var posts = Enumerable.Range(0, uses)
            .Select(index => Post($"{index + 1}", Start.AddHours(index), text: "release ⚡", views: 100))
            .ToList();

        // Act
        var tab = HighlightsProbe.Of(new ChannelAnalysisResult("chan1", "Dev News", posts, new StatisticsConfiguration()));

        // Assert
        tab.ShowsTopEmoji.Should().Be(shown);
        if (shown)
            tab.TopEmojiValue.Should().Be("⚡");
    }

    [Theory]
    [InlineData("release", null)]
    [InlineData("release #news", "#news")]
    public void TopHashtagCard_ShowsOnlyWhereAPostHasOne(string text, string? shown) =>
        HighlightsProbe.Of(new ChannelAnalysisResult("chan1", "Dev News", [Post("1", Start, text: text, views: 100)], new StatisticsConfiguration()))
            .TopHashtagValue.Should().Be(shown);

    [Fact]
    public void BiggestDay_ShowsItsPostCount_AndNamesTheDayInTheCaption_LikeAChat()
    {
        // Arrange
        var posts = new[]
        {
            Post("1", Start, text: "a", views: 100),
            Post("2", Start.AddHours(1), text: "b", views: 100),
            Post("3", Start.AddDays(1), text: "c", views: 100),
        };

        // Act
        var tab = HighlightsProbe.Of(new ChannelAnalysisResult("chan1", "Dev News", posts, new StatisticsConfiguration()));

        // Assert
        tab.DayValue.Should().Be("2 posts");
        tab.DayCaption.Should().Be(DateFormat.Day(DateOnly.FromDateTime(Start)));
    }

    private sealed class HighlightsProbe : ChannelHighlightsTabComponent
    {
        public static HighlightsProbe Of(ChannelAnalysisResult statistics) => new() { Statistics = statistics };

        public bool ShowsTopEmoji => TopEmoji is not null;

        public string? TopEmojiValue => TopEmoji?.Value;

        public string? TopHashtagValue => TopHashtag?.Value;

        public string DayValue => BiggestDayValue;

        public string DayCaption => BiggestDayCaption;
    }
}
