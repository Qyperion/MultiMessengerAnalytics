using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class CacheStoreSelectionTests
{
    [Fact]
    public void CacheStoresFor_BasicUserInfoAndConversations_MapToTheirSingleStores()
    {
        // Act & Assert
        CacheStoreSelection.CacheStoresFor(UserSettings.CacheBasicUserInfo)
            .Should().Equal(CacheConstants.BasicUserInfoStoreName);
        CacheStoreSelection.CacheStoresFor(UserSettings.CacheConversationsList)
            .Should().Equal(CacheConstants.ConversationsListStoreName);
    }

    [Fact]
    public void CacheStoresFor_Photos_IncludesPrivateGroupAndChannelPhotoStores_TheStickersAndTheMediaPreviews()
    {
        // Act & Assert
        CacheStoreSelection.CacheStoresFor(UserSettings.CachePhotos)
            .Should().BeEquivalentTo(
            [
                CacheConstants.PhotosStoreName,
                CacheConstants.GroupPhotosStoreName,
                CacheConstants.ChannelPhotosStoreName,
                CacheConstants.StickersStoreName,
                CacheConstants.MediaPreviewsStoreName,
            ]);
    }

    [Fact]
    public void CacheStoresFor_MessagesCount_IncludesEveryCountStore()
    {
        // Act & Assert
        CacheStoreSelection.CacheStoresFor(UserSettings.CacheMessagesCount)
            .Should().BeEquivalentTo(
            [
                CacheConstants.MessagesCountStoreName,
                CacheConstants.GroupMessagesCountStoreName,
                CacheConstants.ChannelMessagesCountStoreName,
            ]);
    }

    [Fact]
    public void CacheStoresFor_Messages_IncludesEveryMessageStore()
    {
        // Act & Assert
        CacheStoreSelection.CacheStoresFor(UserSettings.CacheMessages)
            .Should().BeEquivalentTo(
            [
                CacheConstants.MessagesStoreName,
                CacheConstants.MessagesMetaStoreName,
                CacheConstants.GroupMessagesStoreName,
                CacheConstants.GroupMessagesMetaStoreName,
                CacheConstants.ChannelMessagesStoreName,
                CacheConstants.ChannelMessagesMetaStoreName,
                CacheConstants.ChannelCountersMetaStoreName,
            ]);
    }

    [Fact]
    public void CacheStoresFor_CacheEverything_NeverIncludesPersistedAnalyticsStores()
    {
        // Arrange & Act
        var stores = CacheStoreSelection.CacheStoresFor(UserSettings.CacheEverything);

        // Assert
        stores.Should().NotContain(CacheConstants.DialogSummariesStoreName);
        stores.Should().NotContain(CacheConstants.GroupSummariesStoreName);
        stores.Should().NotContain(CacheConstants.GlobalSelectionStoreName);
        stores.Should().NotContain(CacheConstants.EmptyChatsStoreName);
    }

    [Fact]
    public void CacheStoresFor_CacheEverything_NeverIncludesWhatAProviderImported()
    {
        // An imported export is the data itself, not a copy of something the provider can fetch again.

        // Act & Assert
        CacheStoreSelection.CacheStoresFor(UserSettings.CacheEverything)
            .Should().NotContain(CacheConstants.ProviderCorpusStoreName);
    }
}
