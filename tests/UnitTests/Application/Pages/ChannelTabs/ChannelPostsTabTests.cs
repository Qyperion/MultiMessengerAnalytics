using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Pages.ChannelTabs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.ChannelTabs;

public class ChannelPostsTabTests
{
    private static readonly DateTime Start = new(2024, 1, 1, 9, 0, 0);

    [Fact]
    public void Comments_AreShown_OnlyWhenAPostDrewOne()
    {
        // Arrange
        var silent = Channel(Post("1", Start, text: "a", views: 10), Post("2", Start.AddHours(1), text: "b", views: 20));
        var zeroCounts = Channel(Post("1", Start, text: "a", views: 10, comments: 0));
        var discussed = Channel(Post("1", Start, text: "a", views: 10, comments: 0), Post("2", Start.AddHours(1), text: "b", views: 20, comments: 3));

        // Act & Assert
        PostsProbe.Of(silent).ShowsComments.Should().BeFalse("the channel has no comment section");
        PostsProbe.Of(zeroCounts).ShowsComments.Should().BeFalse("no post drew a comment");
        PostsProbe.Of(discussed).ShowsComments.Should().BeTrue();
    }

    [Fact]
    public void NoPostForwardedYet_IsSaidPlainly_NotAsAMissingCount()
    {
        // Arrange
        var tab = PostsProbe.Of(Channel(Post("1", Start, text: "a", views: 10, forwards: 0), Post("2", Start.AddHours(1), text: "b", views: 20, forwards: 0)));

        // Act
        tab.Choose(PostRanking.Forwards);

        // Assert
        tab.ShownPostIds.Should().BeEmpty();
        tab.Empty.Should().Be("No post has been forwarded yet; the ranking lists only posts with at least one forward.");
    }

    [Theory]
    [InlineData(1, "No forwarded post among posts with at least 1 view.")]
    [InlineData(250, "No forwarded post among posts with at least 250 views.")]
    public void ViralityWithoutPosts_NamesTheViewFloor(int minViews, string expected)
    {
        // Arrange
        var configuration = new StatisticsConfiguration { MinViewsForRateMetrics = minViews };
        var tab = PostsProbe.Of(new ChannelAnalysisResult("chan1", "Dev News", [Post("1", Start, text: "a", views: 10, forwards: 0)], configuration));

        // Act
        tab.Choose(PostRanking.Virality);

        // Assert
        tab.Empty.Should().Be(expected);
    }

    [Fact]
    public void Switch_ShowsThePostsOfTheChosenRanking_ViewsFirst()
    {
        // Arrange
        var channel = Channel(
            Post("1", Start, text: "a", views: 3000, forwards: 1, comments: 5),
            Post("2", Start.AddHours(1), text: "b", views: 1000, forwards: 9, comments: 0),
            Post("3", Start.AddHours(2), text: "c", views: 2000, forwards: 4, comments: 2));
        var tab = PostsProbe.Of(channel);

        // Act & Assert
        tab.ShownRanking.Should().Be(PostRanking.Views);
        tab.ShownPostIds.Should().Equal("1", "3", "2");

        tab.Choose(PostRanking.Forwards);
        tab.ShownPostIds.Should().Equal("2", "3", "1");

        tab.Choose(PostRanking.Comments);
        tab.ShownPostIds.Should().Equal("1", "3");

        tab.Choose(PostRanking.Virality);
        tab.ShownPostIds.Should().Equal("2", "3", "1");
    }

    [Fact]
    public void Comments_AreOffered_OnlyWhenAPostDrewOne()
    {
        // Arrange
        var silent = Channel(Post("1", Start, text: "a", views: 10));
        var discussed = Channel(Post("1", Start, text: "a", views: 10, comments: 3));

        // Act & Assert
        PostsProbe.Of(silent).Offered.Should().Equal(PostRanking.Views, PostRanking.Forwards, PostRanking.Reactions, PostRanking.Virality);
        PostsProbe.Of(discussed).Offered.Should().Equal(Enum.GetValues<PostRanking>());
    }

    [Fact]
    public void CommentsRanking_FallsBackToViews_WhenTheNewAnalysisHasNoComments()
    {
        // Arrange
        var tab = PostsProbe.Of(Channel(Post("1", Start, text: "a", views: 10, comments: 3)));
        tab.Choose(PostRanking.Comments);

        // Act
        tab.Show(Channel(Post("1", Start, text: "a", views: 10)));

        // Assert
        tab.ShownRanking.Should().Be(PostRanking.Views);
    }

    [Fact]
    public void ARebuiltTab_OpensOnTheRankingItWasLeftOn()
    {
        // Arrange
        var channel = Channel(Post("1", Start, text: "a", views: 10));
        var page = new CardViews();
        PostsProbe.Of(channel, page: page).Choose(PostRanking.Virality);

        // Act
        var rebuilt = PostsProbe.Of(channel, page: page);

        // Assert
        rebuilt.ShownRanking.Should().Be(PostRanking.Virality);
    }

    [Fact]
    public void WithoutPostCounters_OnlyTheReactionsRankingIsOffered_AndShownFirst()
    {
        // Arrange
        var channel = Channel(
            Post("1", Start, text: "a", reactions: [new Reaction { Emoji = "👍", Count = 4 }]),
            Post("2", Start.AddHours(1), text: "b", reactions: [new Reaction { Emoji = "👍", Count = 9 }]));

        // Act
        var tab = PostsProbe.Of(channel, ProviderData.None);

        // Assert
        tab.Offered.Should().Equal(PostRanking.Reactions);
        tab.ShownRanking.Should().Be(PostRanking.Reactions);
        tab.ShownPostIds.Should().Equal("2", "1");
        tab.Note.Should().Be(ProviderSets.NoteFor(ProviderData.PostCounters));
        PostsProbe.Of(channel).Note.Should().BeNull();
    }

    [Fact]
    public void Table_HighlightsOnlyTheRankedCountersColumn()
    {
        // Arrange
        var byForwards = TableProbe.RankedOn(PostRanking.Forwards);
        var byVirality = TableProbe.RankedOn(PostRanking.Virality);

        // Act & Assert
        byForwards.ClassOf(PostRanking.Forwards).Should().Be("ranked-column");
        byForwards.ClassOf(PostRanking.Views).Should().BeNull();
        byVirality.ClassOf(PostRanking.Virality).Should().Be("ranked-column");
        new[] { PostRanking.Views, PostRanking.Forwards, PostRanking.Reactions, PostRanking.Comments }
            .Select(byVirality.ClassOf).Should().OnlyContain(cls => cls == null);
    }

    [Fact]
    public void ViralRanking_ShowsTheShareItRanksBy()
    {
        // Arrange — 4 forwards of 101 views outrank 225 of 5 800.
        using var _ = CultureScope.Invariant();
        var channel = Channel(
            Post("1", Start, text: "a", views: 5800, forwards: 225),
            Post("2", Start.AddHours(1), text: "b", views: 101, forwards: 4));
        var tab = PostsProbe.Of(channel);
        tab.Choose(PostRanking.Virality);

        // Act
        var table = TableProbe.RankedOn(PostRanking.Virality);

        // Assert
        table.ShowsShare.Should().BeTrue();
        TableProbe.RankedOn(PostRanking.Forwards).ShowsShare.Should().BeFalse();
        tab.RankedPostsShown.Select(TableProbe.ShareOf).Should().Equal("3.96%", "3.88%");
    }

    private static ChannelAnalysisResult Channel(params Message[] posts) => new("chan1", "Dev News", posts, new StatisticsConfiguration());

    private sealed class PostsProbe : ChannelPostsTabComponent
    {
        public static PostsProbe Of(ChannelAnalysisResult statistics, ProviderData? data = null, CardViews? page = null)
        {
            var probe = new PostsProbe { AppState = ProviderAppState.Telling(data ?? ProviderSets.AllData), PageCardViews = page };
            probe.Show(statistics.ToldOnly(data ?? ProviderSets.AllData));
            return probe;
        }

        public string? Note => PostCountersNote;

        public bool ShowsComments => HasComments;

        public IReadOnlyList<PostRanking> Offered => Rankings;

        public PostRanking ShownRanking => Ranking;

        public IReadOnlyList<string> ShownPostIds => [.. RankedPosts.Select(post => post.PostId)];

        public IReadOnlyList<PostProjection> RankedPostsShown => RankedPosts;

        public void Choose(PostRanking ranking) => Ranking = ranking;

        public string Empty => EmptyDescription;

        public void Show(ChannelAnalysisResult statistics)
        {
            Statistics = statistics;
            OnParametersSet();
        }
    }

    private sealed class TableProbe : PostBreakdownTableComponent
    {
        public static TableProbe RankedOn(PostRanking ranking) => new() { RankedBy = ranking };

        public string? ClassOf(PostRanking counter) => ColumnClass(counter);

        public bool ShowsShare => ShowsVirality;

        public static string ShareOf(PostProjection post) => ViralityText(post);
    }
}
