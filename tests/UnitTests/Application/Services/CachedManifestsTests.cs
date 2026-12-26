using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class CachedManifestsTests
{
    private const string Store = "MessagesMeta";

    [Fact]
    public async Task ReadAsync_KeepsOnlyCurrentManifestsWithChunks_OfTheStore()
    {
        // Arrange
        var cache = new FakeCacheService();
        cache.Seed("cached", Store, Manifest(CachedMessagesManifest.CurrentSchemaVersion, chunkCount: 3));
        cache.Seed("empty", Store, Manifest(CachedMessagesManifest.CurrentSchemaVersion, chunkCount: 0));
        cache.Seed("stale-schema", Store, Manifest(CachedMessagesManifest.CurrentSchemaVersion - 1, chunkCount: 3));
        cache.Seed("other-store", "ChannelMessagesMeta", Manifest(CachedMessagesManifest.CurrentSchemaVersion, chunkCount: 3));

        // Act
        var manifests = await CachedManifests.ReadAsync(cache, Store);

        // Assert
        manifests.Keys.Should().BeEquivalentTo(["cached"]);
        manifests["cached"].ChunkCount.Should().Be(3);
    }

    [Fact]
    public async Task ReadEachAsync_ReadsEachKindFromItsOwnStore_SoAPrivateChatAndAGroupOfOneIdStayApart()
    {
        // Arrange
        var cache = new FakeCacheService();
        cache.Seed("1", CacheConstants.MessagesMetaStoreName, Manifest(CachedMessagesManifest.CurrentSchemaVersion, chunkCount: 3));
        cache.Seed("1", CacheConstants.GroupMessagesMetaStoreName, Manifest(CachedMessagesManifest.CurrentSchemaVersion, chunkCount: 5));
        cache.Seed("2", CacheConstants.ChannelMessagesMetaStoreName, Manifest(CachedMessagesManifest.CurrentSchemaVersion, chunkCount: 1));

        // Act
        var manifests = await CachedManifests.ReadEachAsync(cache, ConversationKind.Private, ConversationKind.Group);

        // Assert
        manifests.Keys.Should().BeEquivalentTo([ConversationKind.Private, ConversationKind.Group]);
        manifests[ConversationKind.Private]["1"].ChunkCount.Should().Be(3);
        manifests[ConversationKind.Group]["1"].ChunkCount.Should().Be(5);
    }

    private static CachedMessagesManifest Manifest(int schemaVersion, int chunkCount) =>
        new() { SchemaVersion = schemaVersion, ChunkCount = chunkCount };
}
