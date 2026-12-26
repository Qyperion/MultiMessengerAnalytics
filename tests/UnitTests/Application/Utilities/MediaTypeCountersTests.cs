using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class MediaTypeCountersTests
{
    [Fact]
    public void Order_HoldsEveryMediaTypeOnce_ButNone()
    {
        // Assert
        MediaTypeCounters.Order.Should().OnlyHaveUniqueItems()
            .And.BeEquivalentTo(Enum.GetValues<MediaType>().Where(type => type != MediaType.None),
                "a new media type needs a bucket before the charts can show it");
        MediaTypeCounters.Files.Should().Equal(MediaTypeCounters.Order.Where(type => type != MediaType.WebLink));
    }

    [Fact]
    public void FilesOf_ASource_KeepsOnlyItsTypes_InTheUsualOrder()
    {
        // Arrange
        var types = MediaTypeSet.Of([MediaType.Other, MediaType.SharedPost, MediaType.Photo, MediaType.WebLink]);

        // Act
        var files = MediaTypeCounters.FilesOf(types);

        // Assert
        files.Should().Equal(MediaType.Photo, MediaType.SharedPost, MediaType.Other);
    }

    [Fact]
    public void AttachmentsOfAMessenger_AreEveryTypeButTheSharedFeedPosts()
    {
        // Arrange
        MediaType[] shared = [MediaType.SharedReel, MediaType.SharedPost, MediaType.SharedStory];

        // Act
        var files = MediaTypeCounters.FilesOf(MediaTypeSet.Attachments);

        // Assert
        files.Should().Equal(MediaTypeCounters.Files.Except(shared));
    }

    [Fact]
    public void CountOf_ASummarySide_ReadsEachBucketsOwnCounter()
    {
        // Arrange — the n-th bucket counts n.
        var countByType = MediaTypeCounters.Order
            .Select((type, index) => (Type: type, Count: index + 1))
            .ToDictionary(entry => entry.Type, entry => entry.Count);
        var side = new ChatSummarySide
        {
            MediaCounts = MediaCounts.Of(countByType),
            LinksCount = countByType[MediaType.WebLink],
        };

        // Act
        var counts = MediaTypeCounters.Order.Select(side.CountOf);

        // Assert
        counts.Should().Equal(Enumerable.Range(1, MediaTypeCounters.Order.Count));
    }

    [Fact]
    public void CountOf_MediaStatistics_ReadsEachBucketsOwnCounter()
    {
        // Arrange — the n-th file bucket gets n messages; links come from the text.
        var messages = MediaTypeCounters.Files
            .SelectMany((type, index) => Enumerable.Range(0, index + 1).Select(_ => new Message
            {
                MessageId = $"{type}-{index}",
                FromId = "u1",
                Date = new DateTime(2024, 1, 1),
                Media = new Media { Type = type },
            }))
            .Append(MessagesBuilder.CreateMessageFromText("nuget.org and github.com"))
            .ToList();

        // Act
        var statistics = new MediaStatistics(new MessagesCache(messages));

        // Assert
        MediaTypeCounters.Files.Select(statistics.CountOf).Should().Equal(Enumerable.Range(1, MediaTypeCounters.Files.Count));
        statistics.CountOf(MediaType.WebLink).Should().Be(2);
    }
}
