using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Channel;

public class AuthorSignatureStatisticsTests
{
    [Fact]
    public void Attribution_PrefersFromId_ThenPostAuthor_ThenPseudoAuthor()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), fromId: "101", postAuthor: "Alice"),
            Post("p2", new DateTime(2024, 1, 2), fromId: "101"),
            Post("p3", new DateTime(2024, 1, 3), postAuthor: "Bob"),
            Post("p4", new DateTime(2024, 1, 4)),
        };

        // Act
        var stats = AnalysisModules.AuthorSignatures(messages);

        // Assert
        stats.HasSignatures.Should().BeTrue();
        stats.SignedPostsCount.Should().Be(3);
        stats.Authors.Should().HaveCount(3);

        var peerAuthor = stats.Authors.Single(author => author.Key == "101");
        peerAuthor.PostsCount.Should().Be(2);
        peerAuthor.DisplayName.Should().Be("Alice");
        peerAuthor.IsChannelPseudoAuthor.Should().BeFalse();

        stats.Authors.Single(author => author.Key == "Bob").PostsCount.Should().Be(1);

        var pseudo = stats.Authors.Single(author => author.IsChannelPseudoAuthor);
        pseudo.DisplayName.Should().Be(PostAttribution.ChannelPseudoAuthorName);
        pseudo.PostsCount.Should().Be(1);
    }

    [Fact]
    public void Counters_TakeAnAlbumOnce_WhileThePostsAreCountedByMessage()
    {
        // Arrange
        var date = new DateTime(2024, 1, 1);

        // Act
        var author = AnalysisModules.AuthorSignatures(
        [
            .. TenPhotoAlbum(date, postAuthor: "Alice"),
            Post("single", date.AddDays(1), views: 1_000, forwards: 20, postAuthor: "Alice"),
        ]).Authors.Single();

        // Assert
        author.PostsCount.Should().Be(11);
        author.TotalViews.Should().Be(101_000);
        author.MeanViews.Should().Be(50_500);
        author.TotalEngagement.Should().Be(1_020);
        author.EngagementRate.Should().BeApproximately((0.01 + 0.02) / 2, 1e-9);
    }

    [Fact]
    public void SameNamedClassicSignatures_FoldIntoOneAuthor()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), postAuthor: "Alice"),
            Post("p2", new DateTime(2024, 1, 2), postAuthor: "Alice"),
        };

        // Act
        var stats = AnalysisModules.AuthorSignatures(messages);

        // Assert
        stats.Authors.Should().HaveCount(1);
        stats.Authors[0].PostsCount.Should().Be(2);
    }

    [Fact]
    public void ClassicSignatureNamedChannel_StaysSeparateFromPseudoAuthor()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), postAuthor: PostAttribution.ChannelPseudoAuthorName),
            Post("p2", new DateTime(2024, 1, 2)),
        };

        // Act
        var stats = AnalysisModules.AuthorSignatures(messages);

        // Assert
        stats.Authors.Should().HaveCount(2);
        stats.Authors.Count(author => author.IsChannelPseudoAuthor).Should().Be(1);
        stats.HasSignatures.Should().BeTrue();
        stats.SignedPostsCount.Should().Be(1);
    }

    [Fact]
    public void PeerAuthorWithoutSignatureString_DisplaysRawId()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), fromId: "101"),
        };

        // Act
        var stats = AnalysisModules.AuthorSignatures(messages);

        // Assert
        stats.Authors.Single().DisplayName.Should().Be("101");
    }

    [Fact]
    public void PeerDisplayName_UsesMostFrequentSignatureString()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), fromId: "101", postAuthor: "Old Name"),
            Post("p2", new DateTime(2024, 1, 2), fromId: "101", postAuthor: "New Name"),
            Post("p3", new DateTime(2024, 1, 3), fromId: "101", postAuthor: "New Name"),
        };

        var stats = AnalysisModules.AuthorSignatures(messages);

        // Act
        var author = stats.Authors.Single();

        // Assert
        author.PostsCount.Should().Be(3);
        author.DisplayName.Should().Be("New Name");
    }

    [Fact]
    public void UnsignedCorpus_YieldsSinglePseudoAuthor_AndNoSignatures()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), views: 100),
            Post("p2", new DateTime(2024, 1, 2), views: 200),
        };

        // Act
        var stats = AnalysisModules.AuthorSignatures(messages);

        // Assert
        stats.HasSignatures.Should().BeFalse();
        stats.SignedPostsCount.Should().Be(0);
        stats.Authors.Should().HaveCount(1);
        stats.Authors[0].IsChannelPseudoAuthor.Should().BeTrue();
        stats.Authors[0].Share.Should().Be(1);
    }

    [Fact]
    public void Ranking_IsByPostsDescending_WithOrdinalKeyTieBreak()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), postAuthor: "Bob"),
            Post("p2", new DateTime(2024, 1, 2), postAuthor: "Bob"),
            Post("p3", new DateTime(2024, 1, 3), postAuthor: "Carol"),
            Post("p4", new DateTime(2024, 1, 4), postAuthor: "Alice"),
        };

        // Act
        var stats = AnalysisModules.AuthorSignatures(messages);

        // Assert
        stats.Authors.Select(author => author.Key).Should().Equal("Bob", "Alice", "Carol");
        stats.Authors.Sum(author => author.Share).Should().BeApproximately(1, 1e-9);
    }

    [Fact]
    public void CounterMetrics_AreComputedPerAuthor()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), views: 1000, forwards: 50, comments: 10,
                reactions: [React("👍", 40)], postAuthor: "Alice"),
            Post("p2", new DateTime(2024, 1, 5), views: 500, postAuthor: "Alice"),
            Post("p3", new DateTime(2024, 1, 3), postAuthor: "Bob", reactions: [React("🔥", 7)]),
        };

        var stats = AnalysisModules.AuthorSignatures(messages);

        // Act
        var alice = stats.Authors.Single(author => author.Key == "Alice");

        // Assert
        alice.TotalViews.Should().Be(1500);
        alice.MeanViews.Should().BeApproximately(750, 1e-9);
        alice.TotalEngagement.Should().Be(100);
        // Both posts clear the default floor of 100 views: (100/1000 + 0/500) / 2.
        alice.EngagementRate.Should().BeApproximately(0.05, 1e-9);
        alice.FirstPostDate.Should().Be(new DateTime(2024, 1, 1));
        alice.LastPostDate.Should().Be(new DateTime(2024, 1, 5));

        var bob = stats.Authors.Single(author => author.Key == "Bob");
        bob.TotalViews.Should().BeNull();
        bob.MeanViews.Should().BeNull();
        bob.TotalEngagement.Should().Be(7);
        bob.EngagementRate.Should().BeNull();
    }

    [Fact]
    public void EngagementRate_IsFloorGated()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), views: 5, reactions: [React("👍", 5)], postAuthor: "Alice"),
        };

        var stats = AnalysisModules.AuthorSignatures(
            messages, new StatisticsConfiguration { MinViewsForRateMetrics = 100 });

        // Act
        var alice = stats.Authors.Single();

        // Assert
        alice.MeanViews.Should().Be(5);
        alice.EngagementRate.Should().BeNull();
    }

    [Fact]
    public void TopCategory_IsTheAuthorsMostPostedComposition()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), media: MediaType.Photo, postAuthor: "Alice"),
            Post("p2", new DateTime(2024, 1, 2), media: MediaType.Photo, postAuthor: "Alice"),
            Post("p3", new DateTime(2024, 1, 3), text: "a text post", postAuthor: "Alice"),
        };

        // Act
        var stats = AnalysisModules.AuthorSignatures(messages);

        // Assert
        stats.Authors.Single().TopCategory.Should().Be(MessageCompositionCategory.Media);
    }

    [Fact]
    public void AuthorPosts_SumToCorpusSize()
    {
        // Arrange & Act
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), fromId: "101"),
            Post("p2", new DateTime(2024, 1, 2), postAuthor: "Bob"),
            Post("p3", new DateTime(2024, 1, 3)),
            Post("p4", new DateTime(2024, 1, 4)),
        };

        var stats = AnalysisModules.AuthorSignatures(messages);

        // Assert
        stats.Authors.Sum(author => author.PostsCount).Should().Be(messages.Count);
    }

    [Fact]
    public void EmptyCorpus_YieldsNoAuthors()
    {
        // Arrange & Act
        var stats = AnalysisModules.AuthorSignatures(new List<Message>());

        // Assert
        stats.Authors.Should().BeEmpty();
        stats.HasSignatures.Should().BeFalse();
    }

    [Fact]
    public void Determinism_SameCorpusProducesIdenticalOrdering()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), postAuthor: "Bob"),
            Post("p2", new DateTime(2024, 1, 2), postAuthor: "Alice"),
            Post("p3", new DateTime(2024, 1, 3), fromId: "101"),
            Post("p4", new DateTime(2024, 1, 4)),
        };

        var first = AnalysisModules.AuthorSignatures(messages);

        // Act
        var second = AnalysisModules.AuthorSignatures(messages);

        // Assert
        second.Authors.Select(author => author.Key).Should().Equal(first.Authors.Select(author => author.Key));
    }
}
