using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

public class MessageCacheStoresTests
{
    [Fact]
    public void DialogAndGroup_KeepChunksAndManifestsInStoresOfTheirOwn_AsAUserAndAGroupCanShareARawId()
    {
        // Act & Assert
        MessageCacheStores.Chunks(ConversationKind.Private).Should().Be(CacheConstants.MessagesStoreName);
        MessageCacheStores.Chunks(ConversationKind.Group).Should().Be(CacheConstants.GroupMessagesStoreName);

        MessageCacheStores.Manifest(ConversationKind.Private).Should().Be(CacheConstants.MessagesMetaStoreName);
        MessageCacheStores.Manifest(ConversationKind.Group).Should().Be(CacheConstants.GroupMessagesMetaStoreName);
    }

    [Fact]
    public void Count_UsesTheStoreEachKindsListScoutReads()
    {
        // A group count written to the private store would miss the groups list's scout.

        // Act & Assert
        MessageCacheStores.Count(ConversationKind.Private).Should().Be(CacheConstants.MessagesCountStoreName);
        MessageCacheStores.Count(ConversationKind.Group).Should().Be(CacheConstants.GroupMessagesCountStoreName);
    }

    [Fact]
    public void Photos_UseAStorePerKind_AsTheListScoutsAndTheUserPhotoStepDo()
    {
        // Act & Assert
        MessageCacheStores.Photos(ConversationKind.Private).Should().Be(CacheConstants.PhotosStoreName);
        MessageCacheStores.Photos(ConversationKind.Group).Should().Be(CacheConstants.GroupPhotosStoreName);
        MessageCacheStores.Photos(ConversationKind.Channel).Should().Be(CacheConstants.ChannelPhotosStoreName);
    }

    [Fact]
    public void OfEveryKind_ListsEachStoreOnce_InTheOrderOfTheKinds()
    {
        // Act & Assert
        MessageCacheStores.OfEveryKind(MessageCacheStores.Chunks)
            .Should().Equal(CacheConstants.MessagesStoreName, CacheConstants.GroupMessagesStoreName, CacheConstants.ChannelMessagesStoreName);
    }

    [Fact]
    public void Channel_UsesDedicatedStores()
    {
        // Act & Assert
        MessageCacheStores.Chunks(ConversationKind.Channel).Should().Be(CacheConstants.ChannelMessagesStoreName);
        MessageCacheStores.Manifest(ConversationKind.Channel).Should().Be(CacheConstants.ChannelMessagesMetaStoreName);
        MessageCacheStores.Count(ConversationKind.Channel).Should().Be(CacheConstants.ChannelMessagesCountStoreName);
    }

    [Fact]
    public void EqualIdChannelAndGroup_ProduceDistinctChunkCacheEntries()
    {
        // A basic group and a channel can share a raw id and so a chunk key; only the channel store keeps them apart.

        // Arrange
        var chunkKey = MessageCacheStores.ChunkKey("1500", 0);

        var groupEntry = (Store: MessageCacheStores.Chunks(ConversationKind.Group), Key: chunkKey);

        // Act
        var channelEntry = (Store: MessageCacheStores.Chunks(ConversationKind.Channel), Key: chunkKey);

        // Assert
        channelEntry.Should().NotBe(groupEntry);
        channelEntry.Key.Should().Be(groupEntry.Key, "the collision is on the raw id — only the store disambiguates");
    }

    [Fact]
    public void ChunkKey_IsTheConversationIdAndChunkIndex_UnderTheConversationsPrefix()
    {
        // Act & Assert
        MessageCacheStores.ChunkKey("1500", 12).Should().Be("1500:12");
        MessageCacheStores.ChunkKey("1500", 12).Should().StartWith(MessageCacheStores.ChunkKeyPrefix("1500"));
        MessageCacheStores.ChunkKey("15000", 0).Should().NotStartWith(MessageCacheStores.ChunkKeyPrefix("1500"));
    }

    [Fact]
    public void EqualIdChannelAndGroup_ProduceDistinctManifestAndCountStores()
    {
        // Act & Assert
        MessageCacheStores.Manifest(ConversationKind.Channel).Should().NotBe(MessageCacheStores.Manifest(ConversationKind.Group));
        MessageCacheStores.Count(ConversationKind.Channel).Should().NotBe(MessageCacheStores.Count(ConversationKind.Group));
    }
}
