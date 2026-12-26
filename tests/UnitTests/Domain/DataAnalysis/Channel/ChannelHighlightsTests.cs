using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Channel;

public class ChannelHighlightsTests
{
    [Fact]
    public void CounterRecords_PickTheStandoutPost()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), text: "short", views: 100, forwards: 5, comments: 2,
                reactions: [React("👍", 3)]),
            Post("p2", new DateTime(2024, 1, 2), text: "this is a much longer post body than the others",
                views: 900, forwards: 50, comments: 20, reactions: [React("❤️", 10), React("🔥", 5)]),
            Post("p3", new DateTime(2024, 1, 3), text: "medium length text", views: 300, forwards: 10, comments: 8,
                reactions: [React("👍", 1)]),
        };

        // Act
        var highlights = Build(messages);

        // Assert
        highlights.MostViewedPost!.PostId.Should().Be("p2");
        highlights.MostViewedPost.Value.Should().Be(900);
        highlights.MostForwardedPost!.PostId.Should().Be("p2");
        highlights.MostForwardedPost.Value.Should().Be(50);
        highlights.MostReactedPost!.PostId.Should().Be("p2");
        highlights.MostReactedPost.Value.Should().Be(15);
        highlights.MostCommentedPost!.PostId.Should().Be("p2");
        highlights.MostCommentedPost.Value.Should().Be(20);
        highlights.LongestPost!.PostId.Should().Be("p2");
    }

    [Fact]
    public void CounterRecords_CountAnAlbumOnce_AsItsCaptionedElement()
    {
        // Arrange
        var albumDate = new DateTime(2024, 4, 14, 17, 46, 0);
        var messages = new List<Message>
        {
            Post("a1", albumDate, views: 900, forwards: 40, media: MediaType.Photo, groupedId: "g1"),
            Post("a2", albumDate, text: "Knowledge tree", views: 900, forwards: 40, media: MediaType.Photo, groupedId: "g1"),
            Post("p1", new DateTime(2024, 4, 15), text: "single", views: 500, forwards: 10),
        };

        // Act
        var highlights = Build(messages);

        // Assert
        highlights.MostViewedPost!.PostId.Should().Be("a2");
        highlights.MostViewedPost.Value.Should().Be(900);
        highlights.MostViewedPost.TextPreview.Should().Be("Knowledge tree");
        highlights.MostForwardedPost!.PostId.Should().Be("a2");
        highlights.MostForwardedPost.Value.Should().Be(40);
    }

    [Fact]
    public void TopWordEmojiHashtag_AreForwardedFromTheReusedScope()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), text: "#news telegram telegram update 🚀"),
            Post("p2", new DateTime(2024, 1, 2), text: "telegram release 🚀"),
            Post("p3", new DateTime(2024, 1, 3), text: "#news sport"),
        };

        // Act
        var highlights = Build(messages);

        // Assert
        highlights.TopWords.Should().ContainSingle();
        highlights.TopWords[0].Word.Should().Be("telegram");
        highlights.TopWords[0].Count.Should().Be(3);

        highlights.TopEmoji.Should().NotBeNull();
        highlights.TopEmoji.Emoji.Should().Be("🚀");
        highlights.TopEmoji.Count.Should().Be(2);

        highlights.TopHashtag.Should().NotBeNull();
        highlights.TopHashtag.Hashtag.Should().Be("news");
        highlights.TopHashtag.Count.Should().Be(2);
    }

    [Fact]
    public void TopWord_SkipsWordsShorterThanTheDialogMinimum()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), text: "и и и в в telegram"),
            Post("p2", new DateTime(2024, 1, 2), text: "и в на telegram"),
        };

        // Act
        var highlights = Build(messages);

        // Assert
        highlights.TopWords.Should().ContainSingle();
        highlights.TopWords[0].Word.Should().Be("telegram");
        highlights.TopWords[0].Count.Should().Be(2);
    }

    [Fact]
    public void TopWord_CountsThreeLetterWords()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), text: "net net telegram"),
            Post("p2", new DateTime(2024, 1, 2), text: "net telegram"),
        };

        // Act
        var highlights = Build(messages);

        // Assert
        highlights.TopWords[0].Word.Should().Be("net");
        highlights.TopWords[0].Count.Should().Be(3);
    }

    [Fact]
    public void TopWords_AreEmpty_WhenNoWordReachesTheMinimumLength()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), text: "и в на"),
        };

        // Act
        var highlights = Build(messages);

        // Assert
        highlights.TopWords.Should().BeEmpty();
    }

    [Fact]
    public void TopWords_KeepCommonWordsRankedAboveTheFirstUncommonOne()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), text: "если если если telegram"),
            Post("p2", new DateTime(2024, 1, 2), text: "если telegram"),
        };

        // Act
        var highlights = Build(messages);

        // Assert
        highlights.TopWords.Select(word => word.Word).Should().Equal("если", "telegram");
    }

    [Fact]
    public void BiggestDayAndBusiestHour_CountPosts()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("b", new DateTime(2024, 1, 1, 9, 15, 0)),
            Post("a", new DateTime(2024, 1, 1, 9, 0, 0)),
            Post("c", new DateTime(2024, 1, 1, 9, 30, 0)),
            Post("d", new DateTime(2024, 1, 2, 12, 0, 0)),
        };

        // Act
        var highlights = Build(messages);

        // Assert
        highlights.BiggestDay!.Date.Should().Be(new DateTime(2024, 1, 1));
        highlights.BiggestDay.MessagesCount.Should().Be(3);
        highlights.BiggestDay.FirstMessageId.Should().Be("a");
        highlights.BusiestHour!.Hour.Should().Be(9);
        highlights.BusiestHour.MessagesCount.Should().Be(3);
    }

    [Fact]
    public void CounterRecords_AreNull_WhenNoPostReportsCounters()
    {
        // Arrange
        var messages = new List<Message>
        {
            Post("p1", new DateTime(2024, 1, 1), text: "plain body"),
            Post("p2", new DateTime(2024, 1, 2), text: "another plain body"),
        };

        // Act
        var highlights = Build(messages);

        // Assert
        highlights.MostViewedPost.Should().BeNull();
        highlights.MostForwardedPost.Should().BeNull();
        highlights.MostReactedPost.Should().BeNull();
        highlights.MostCommentedPost.Should().BeNull();
        highlights.LongestPost.Should().NotBeNull();
        highlights.TopWords.Should().NotBeEmpty();
    }

    [Fact]
    public void EmptyCorpus_LeavesEveryRecordOut()
    {
        // Arrange
        var empty = new List<Message>();

        // Act
        var highlights = AnalysisModules.ChannelHighlights(empty, new WordsStatistics(new MessagesCache(empty)), new DateStatistics(new MessagesCache(empty), DayBoundary.Default), DayBoundary.Default);

        // Assert
        highlights.BiggestDay.Should().BeNull();
        highlights.BusiestHour.Should().BeNull();
        highlights.LongestStreak.Should().BeNull();
        highlights.LongestSilence.Should().BeNull();
        highlights.MostViewedPost.Should().BeNull();
        highlights.TopWords.Should().BeEmpty();
    }

    private static ChannelHighlights Build(List<Message> messages) =>
        AnalysisModules.ChannelHighlights(messages, new WordsStatistics(new MessagesCache(messages)), new DateStatistics(new MessagesCache(messages), DayBoundary.Default), DayBoundary.Default);
}
