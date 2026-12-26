using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Media;

public sealed class MediaCountsTests
{
    private static readonly IReadOnlyDictionary<MediaType, int>? NothingStored = null;

    [Fact]
    public void Count_LeavesOutMessagesWithoutMediaAndLinkPreviews()
    {
        // Act
        var counts = MediaCounts.Count([MediaType.Photo, MediaType.None, MediaType.WebLink, MediaType.Photo, MediaType.VoiceMsg]);

        // Assert
        counts[MediaType.Photo].Should().Be(2);
        counts[MediaType.VoiceMsg].Should().Be(1);
        counts.Total.Should().Be(3);
    }

    [Theory]
    [InlineData(MediaType.None)]
    [InlineData(MediaType.WebLink)]
    [InlineData((MediaType)99)]
    public void Indexer_OfATypeCountedNowhere_Throws(MediaType type)
    {
        // Act
        var read = () => MediaCounts.None[type];

        // Assert
        read.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Sum_AddsEachTypeOnItsOwn()
    {
        // Arrange
        var first = MediaCounts.Of((MediaType.Photo, 2), (MediaType.SharedReel, 1));
        var second = MediaCounts.Of((MediaType.Photo, 3), (MediaType.Sticker, 4));

        // Act
        var sum = MediaCounts.Sum([first, second, MediaCounts.None]);

        // Assert
        sum.ByType.Should().Equal(new Dictionary<MediaType, int>
        {
            [MediaType.Photo] = 5,
            [MediaType.Sticker] = 4,
            [MediaType.SharedReel] = 1,
        });
        sum.Total.Should().Be(10);
    }

    [Fact]
    public void ByType_ListsOnlyTheTypesWithAMessage_InTheEnumsOrder()
    {
        // Arrange
        var counts = MediaCounts.Of((MediaType.Contact, 1), (MediaType.Video, 0), (MediaType.Audio, 2));

        // Act
        var byType = counts.ByType;

        // Assert
        byType.Keys.Should().Equal(MediaType.Audio, MediaType.Contact);
    }

    [Fact]
    public void Of_ByType_GivesTheSameCountsBack_AndDropsATypeCountedNowhere()
    {
        // Arrange
        var stored = new Dictionary<MediaType, int> { [MediaType.Gif] = 3, [MediaType.WebLink] = 7 };

        // Act
        var counts = MediaCounts.Of(stored);

        // Assert
        counts.ByType.Should().Equal(new Dictionary<MediaType, int> { [MediaType.Gif] = 3 });
        MediaCounts.Of(counts.ByType).ByType.Should().Equal(counts.ByType);
        MediaCounts.Of(NothingStored).Total.Should().Be(0);
    }
}
