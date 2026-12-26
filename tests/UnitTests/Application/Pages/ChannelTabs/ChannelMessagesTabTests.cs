using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Application.Pages.ChannelTabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.ChannelTabs;

public class ChannelMessagesTabTests
{
    private static readonly DateTime Start = new(2024, 1, 1, 9, 0, 0);

    [Theory]
    [InlineData(new[] { "", "" }, false)]
    [InlineData(new[] { "Ann", "" }, false)]
    [InlineData(new[] { "Ann", "Bob", "" }, true)]
    public async Task TheAuthorField_ComesWithTwoSignedAuthors(string[] signatures, bool offered)
    {
        // Arrange
        await using var host = new TabRenderHost(new ScopedAppState());

        // Act
        var markup = await host.RenderAsync(
            typeof(ChannelMessagesTab),
            new Dictionary<string, object> { [nameof(ChannelTabBase.Statistics)] = Channel(signatures) },
            []);

        // Assert
        markup.Contains(SearchNoun.Post.AuthorsPlaceholder, StringComparison.Ordinal).Should().Be(offered);
    }

    [Fact]
    public void TheAuthors_AreThoseWhoSigned_BusiestFirst_WithoutTheChannelItself()
    {
        // Act
        var authors = new TabProbe(Channel("Ann", "", "Bob", "", "Bob", "")).Authors;

        // Assert
        authors.Select(author => author.Name).Should().Equal("Bob", "Ann");
        authors.Select(author => author.Id).Should().OnlyHaveUniqueItems();
    }

    private static ChannelAnalysisResult Channel(params string[] signatures) => new(
        "c", "Dev News",
        [.. signatures.Select((signature, index) => Post($"{index}", Start.AddDays(index), text: "post", postAuthor: signature))],
        new StatisticsConfiguration());

    private sealed class TabProbe : ChannelMessagesTabComponent
    {
        public TabProbe(ChannelAnalysisResult statistics) => Statistics = statistics;

        public IReadOnlyList<SearchAuthor> Authors => SearchAuthors;
    }
}
