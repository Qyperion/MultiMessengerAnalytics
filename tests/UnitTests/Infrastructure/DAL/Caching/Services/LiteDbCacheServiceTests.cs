using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Encryption;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.Caching.Services;

public class LiteDbCacheServiceTests
{
    [Fact]
    public async Task SaveAndTryGet_WithAllowedDto_RoundTripsValue()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        var user = CreateUser("user-1", "Ada");

        var saved = await cache.Save("user", user, "Users", TestContext.Current.CancellationToken);

        // Act
        var (found, value) = await cache.TryGet("user", "Users", TestContext.Current.CancellationToken);

        // Assert
        saved.Should().BeTrue();
        found.Should().BeTrue();
        value.Should().BeOfType<DtoUser>();
        var restored = (DtoUser)value;
        restored.Id.Id.Should().Be(user.Id.Id);
        restored.FirstName.Should().Be(user.FirstName);
        restored.LastName.Should().Be(user.LastName);
    }

    [Fact]
    public async Task SaveAndTryGet_WithChannelCountersManifest_RoundTripsValue()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        var manifest = new ChannelCountersManifest { RefreshedAtUtc = new DateTime(2026, 7, 1, 12, 30, 0, DateTimeKind.Utc) };

        var saved = await cache.Save("channel-1", manifest, CacheConstants.ChannelCountersMetaStoreName, TestContext.Current.CancellationToken);

        // Act
        var (found, value) = await cache.TryGet("channel-1", CacheConstants.ChannelCountersMetaStoreName, TestContext.Current.CancellationToken);

        // Assert
        saved.Should().BeTrue();
        found.Should().BeTrue();
        value.Should().BeOfType<ChannelCountersManifest>()
            .Which.RefreshedAtUtc.Should().Be(manifest.RefreshedAtUtc);
    }

    [Fact]
    public async Task Save_WithSameIdInDifferentStores_DoesNotConflict()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());

        await cache.Save("same", 1, "FirstStore", cancellationToken);
        await cache.Save("same", 2, "SecondStore", cancellationToken);

        var first = await cache.TryGet("same", "FirstStore", cancellationToken);

        // Act
        var second = await cache.TryGet("same", "SecondStore", cancellationToken);

        // Assert
        first.Found.Should().BeTrue();
        first.Value.Should().Be(1);
        second.Found.Should().BeTrue();
        second.Value.Should().Be(2);
    }

    [Fact]
    public async Task TryGet_WithMissingEntry_ReturnsCacheMiss()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());

        // Act
        var result = await cache.TryGet("missing", "Store", TestContext.Current.CancellationToken);

        // Assert
        result.Found.Should().BeFalse();
        result.Value.Should().BeNull();
    }

    [Fact]
    public async Task GetAll_ReturnsEntriesOnlyFromRequestedStore()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        await cache.Save("a", 1, "TargetStore", cancellationToken);
        await cache.Save("b", 2, "TargetStore", cancellationToken);
        await cache.Save("c", 3, "OtherStore", cancellationToken);

        // Act
        var entries = await cache.GetAll("", "TargetStore", cancellationToken);

        // Assert
        entries.Should().HaveCount(2);
        entries.Should().BeEquivalentTo(
        [
            (Id: "a", Entry: 1),
            (Id: "b", Entry: (object)2),
        ]);
    }

    [Fact]
    public async Task GetByIds_ReturnsRequestedEntriesInRequestedOrder_SkippingMissingOnes()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        await cache.Save("a", 1, "TargetStore", cancellationToken);
        await cache.Save("b", 2, "TargetStore", cancellationToken);
        await cache.Save("c", 3, "TargetStore", cancellationToken);
        await cache.Save("d", 4, "OtherStore", cancellationToken);

        // Act
        var entries = await cache.GetByIds(["c", "missing", "a", "d"], "TargetStore", cancellationToken);

        // Assert
        entries.Should().Equal(
        [
            (Id: "c", Entry: 3),
            (Id: "a", Entry: 1),
        ]);
    }

    [Fact]
    public async Task ClearAll_RemovesOnlyRequestedStoreEntries()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        await cache.Save("same", 1, "StoreToClear", cancellationToken);
        await cache.Save("same", 2, "StoreToKeep", cancellationToken);

        await cache.ClearAll("StoreToClear", cancellationToken);

        var cleared = await cache.TryGet("same", "StoreToClear", cancellationToken);

        // Act
        var kept = await cache.TryGet("same", "StoreToKeep", cancellationToken);

        // Assert
        cleared.Found.Should().BeFalse();
        cleared.Value.Should().BeNull();
        kept.Found.Should().BeTrue();
        kept.Value.Should().Be(2);
    }

    [Fact]
    public async Task DeleteByPrefix_RemovesOnlyEntriesWithMatchingPrefix()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        await cache.Save("sessions:s1:a", 1, "Store", cancellationToken);
        await cache.Save("sessions:s1:b", 2, "Store", cancellationToken);
        await cache.Save("sessions:s2:c", 3, "Store", cancellationToken);

        // Act
        await cache.DeleteByPrefix("sessions:s1:", "Store", cancellationToken);

        // Assert
        (await cache.TryGet("sessions:s1:a", "Store", cancellationToken)).Found.Should().BeFalse();
        (await cache.TryGet("sessions:s1:b", "Store", cancellationToken)).Found.Should().BeFalse();
        var kept = await cache.TryGet("sessions:s2:c", "Store", cancellationToken);
        kept.Found.Should().BeTrue();
        kept.Value.Should().Be(3);
    }

    [Fact]
    public async Task GetIds_ReturnsTheIdsWithThePrefix_OfThatStoreOnly()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        await cache.Save("sessions:s1:a", 1, "Store", cancellationToken);
        await cache.Save("sessions:s2:b", 2, "Store", cancellationToken);
        await cache.Save("other", 3, "Store", cancellationToken);
        await cache.Save("sessions:s1:c", 4, "OtherStore", cancellationToken);

        // Act
        var ids = await cache.GetIds("sessions:", "Store", cancellationToken);

        // Assert
        ids.Should().BeEquivalentTo("sessions:s1:a", "sessions:s2:b");
        (await cache.GetIds("", "Store", cancellationToken)).Should().BeEquivalentTo("sessions:s1:a", "sessions:s2:b", "other");
    }

    [Fact]
    public async Task GetAll_WithAPrefix_ReadsOnlyTheEntriesWithIt()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        const string storeName = "Store";
        TestCaches.SeedRaw(database.Path, storeName, "sessions:s1:a", [1]);
        TestCaches.SeedRaw(database.Path, storeName, "sessions:s2:b", [2]);
        TestCaches.SeedRaw(database.Path, storeName, "other", [3]);
        var transformation = new CountingTransformationManager();
        using var cache = new LiteDbCacheService(transformation, database.Open());

        // Act
        var entries = await cache.GetAll("sessions:s1:", storeName, TestContext.Current.CancellationToken);

        // Assert
        entries.Select(entry => entry.Id).Should().Equal("sessions:s1:a");
        transformation.ReadCount.Should().Be(1);
        (await cache.GetAll("", storeName, TestContext.Current.CancellationToken)).Should().HaveCount(3);
    }

    [Fact]
    public async Task GetEntrySizes_WithAPrefix_ReturnsOnlyTheEntriesWithIt()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        const string storeName = "Store";
        TestCaches.SeedRaw(database.Path, storeName, "sessions:s1:a", [1, 2]);
        TestCaches.SeedRaw(database.Path, storeName, "sessions:s2:b", [3]);
        using var cache = TestCaches.Open(database.Open());

        // Act
        var sizes = await cache.GetEntrySizes("sessions:s1:", storeName, TestContext.Current.CancellationToken);

        // Assert
        sizes.Should().Equal((Id: "sessions:s1:a", Size: new ByteSize(2)));
        (await cache.GetEntrySizes("", storeName, TestContext.Current.CancellationToken)).Should().HaveCount(2);
    }

    [Fact]
    public async Task DeleteByPrefix_DoesNotTouchOtherStores()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        await cache.Save("p:a", 1, "StoreA", cancellationToken);
        await cache.Save("p:a", 2, "StoreB", cancellationToken);

        // Act
        await cache.DeleteByPrefix("p:", "StoreA", cancellationToken);

        // Assert
        (await cache.TryGet("p:a", "StoreA", cancellationToken)).Found.Should().BeFalse();
        var keptOther = await cache.TryGet("p:a", "StoreB", cancellationToken);
        keptOther.Found.Should().BeTrue();
        keptOther.Value.Should().Be(2);
    }

    [Fact]
    public async Task SaveRawBatch_AddsAndOverwritesItsRows_AndLeavesTheRest()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        await cache.SaveRaw("page:0", [1], "Corpus", cancellationToken);
        await cache.SaveRaw("meta", [2], "Corpus", cancellationToken);
        await cache.SaveRaw("page:0", [3], "Other", cancellationToken);

        // Act
        var saved = await cache.SaveRawBatch([("page:0", [7]), ("page:1", [8, 8])], "Corpus", cancellationToken);

        // Assert
        saved.Should().BeTrue();
        (await cache.GetIds("", "Corpus", cancellationToken)).Should().BeEquivalentTo("meta", "page:0", "page:1");
        (await cache.GetRaw("page:0", "Corpus", cancellationToken)).Should().Equal(7);
        (await cache.GetRaw("page:1", "Corpus", cancellationToken)).Should().Equal(8, 8);
        (await cache.GetRaw("meta", "Corpus", cancellationToken)).Should().Equal(2);
        (await cache.GetRaw("page:0", "Other", cancellationToken)).Should().Equal(3);
    }

    [Fact]
    public async Task SaveRawBatch_WhenARowCannotBeWritten_WritesNone()
    {
        // Arrange — the seeded row takes the first encryption, the second row of the batch the failing third.
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open(), new EncryptionFailingOnCall(3));
        await cache.SaveRaw("page:0", [1], "Corpus", cancellationToken);

        // Act
        var saved = await cache.SaveRawBatch([("page:0", [7]), ("page:1", [8]), ("page:2", [9])], "Corpus", cancellationToken);

        // Assert
        saved.Should().BeFalse();
        (await cache.GetIds("", "Corpus", cancellationToken)).Should().BeEquivalentTo("page:0");
        (await cache.GetRaw("page:0", "Corpus", cancellationToken)).Should().Equal(1);
    }

    [Fact]
    public async Task ReplaceRaw_SwapsTheRowsUnderThePrefix_AndLeavesTheRest()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        await cache.SaveRaw("a:old-1", [1], "Auth", cancellationToken);
        await cache.SaveRaw("a:old-2", [2], "Auth", cancellationToken);
        await cache.SaveRaw("b:kept", [3], "Auth", cancellationToken);
        await cache.SaveRaw("a:old-1", [4], "Other", cancellationToken);

        // Act
        var replaced = await cache.ReplaceRaw("a:", [("a:new", [7]), ("a:old-2", [8, 8])], "Auth", cancellationToken);

        // Assert
        replaced.Should().BeTrue();
        (await cache.GetIds("", "Auth", cancellationToken)).Should().BeEquivalentTo("a:new", "a:old-2", "b:kept");
        (await cache.GetRaw("a:new", "Auth", cancellationToken)).Should().Equal(7);
        (await cache.GetRaw("a:old-2", "Auth", cancellationToken)).Should().Equal(8, 8);
        (await cache.GetRaw("b:kept", "Auth", cancellationToken)).Should().Equal(3);
        (await cache.GetRaw("a:old-1", "Other", cancellationToken)).Should().Equal(4);
    }

    [Fact]
    public async Task ReplaceRaw_WhenAWriteFailsMidway_LeavesTheStoreAsItWas()
    {
        // Arrange — the repeated id fails the second insert, after the old rows are deleted and the first one is written.
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        await cache.SaveRaw("a:old-1", [1], "Auth", cancellationToken);
        await cache.SaveRaw("a:old-2", [2], "Auth", cancellationToken);
        await cache.SaveRaw("b:kept", [3], "Auth", cancellationToken);

        // Act
        var replaced = await cache.ReplaceRaw("a:", [("a:new", [7]), ("a:new", [8])], "Auth", cancellationToken);

        // Assert
        replaced.Should().BeFalse();
        (await cache.GetIds("", "Auth", cancellationToken)).Should().BeEquivalentTo("a:old-1", "a:old-2", "b:kept");
        (await cache.GetRaw("a:old-1", "Auth", cancellationToken)).Should().Equal(1);
        (await cache.GetRaw("a:old-2", "Auth", cancellationToken)).Should().Equal(2);
        (await cache.SaveRaw("a:later", [9], "Auth", cancellationToken)).Should().BeTrue();
    }

    [Theory]
    [InlineData("", "a:new")]
    [InlineData("a:", "b:new")]
    public async Task ReplaceRaw_WithAnEmptyPrefixOrAnIdOutsideIt_ChangesNothing(string idPrefix, string newId)
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        await cache.SaveRaw("a:old", [1], "Auth", cancellationToken);

        // Act
        var replaced = await cache.ReplaceRaw(idPrefix, [(newId, [7])], "Auth", cancellationToken);

        // Assert
        replaced.Should().BeFalse();
        (await cache.GetIds("", "Auth", cancellationToken)).Should().BeEquivalentTo("a:old");
    }

    [Fact]
    public async Task DeleteByPrefix_WithEmptyPrefix_IsNoOp()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        await cache.Save("a", 1, "Store", cancellationToken);

        // Act
        await cache.DeleteByPrefix("", "Store", cancellationToken);

        // Assert
        (await cache.TryGet("a", "Store", cancellationToken)).Found.Should().BeTrue();
    }

    [Fact]
    public async Task DeleteByPrefix_OnEmptyStore_DoesNotThrow()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());

        // Act
        var act = async () => await cache.DeleteByPrefix("prefix:", "EmptyStore", TestContext.Current.CancellationToken);

        // Assert
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task SaveRawAndGetRaw_RoundTripsBytes()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        byte[] payload = [10, 20, 30];

        var saved = await cache.SaveRaw("raw", payload, "RawStore", TestContext.Current.CancellationToken);

        // Act
        var result = await cache.GetRaw("raw", "RawStore", TestContext.Current.CancellationToken);

        // Assert
        saved.Should().BeTrue();
        result.Should().Equal(payload);
    }

    [Fact]
    public async Task TryGet_WithCorruptRawPayload_ReturnsCacheMiss()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        const string storeName = "CorruptStore";
        TestCaches.SeedRaw(database.Path, storeName, "bad", [1, 2, 3]);

        using var cache = TestCaches.Open(database.Open());

        // Act
        var result = await cache.TryGet("bad", storeName, TestContext.Current.CancellationToken);

        // Assert
        result.Found.Should().BeFalse();
        result.Value.Should().BeNull();
    }

    [Fact]
    public async Task GetRawStrict_OfAnEntryThatIsNotThere_IsNull()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        await cache.SaveRaw("meta", [1], "Corpus", TestContext.Current.CancellationToken);

        // Act
        var result = await cache.GetRawStrict("conversations", "Corpus", TestContext.Current.CancellationToken);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task GetRawStrict_OfARowOfNoBytes_IsThatRow_NotAMissingOne()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        await cache.SaveRawBatch([("conversations", [])], "Corpus", cancellationToken);

        // Act
        var result = await cache.GetRawStrict("conversations", "Corpus", cancellationToken);

        // Assert
        result.Should().NotBeNull().And.BeEmpty();
    }

    [Fact]
    public async Task GetRawStrict_OfARowThatCannotBeRead_Throws_WhereGetRawReadsAMiss()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        TestCaches.SeedRaw(database.Path, "Corpus", "meta", [1, 2, 3]);
        using var cache = TestCaches.Open(database.Open());

        // Act
        var strict = () => cache.GetRawStrict("meta", "Corpus", cancellationToken);

        // Assert
        await strict.Should().ThrowAsync<Exception>();
        (await cache.GetRaw("meta", "Corpus", cancellationToken)).Should().BeNull();
    }

    [Fact]
    public async Task GetRawStrict_OfARowThatIsNoRawBytes_Throws_WhereGetRawReadsAMiss()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        using var cache = TestCaches.Open(database.Open());
        await cache.Save("meta", 42, "Corpus", cancellationToken);

        // Act
        var strict = () => cache.GetRawStrict("meta", "Corpus", cancellationToken);

        // Assert
        await strict.Should().ThrowAsync<InvalidDataException>();
        (await cache.GetRaw("meta", "Corpus", cancellationToken)).Should().BeNull();
    }

    [Fact]
    public void Dispose_CanBeCalledTwice()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        var cache = TestCaches.Open(database.Open());

        cache.Dispose();

        // Act
        var act = () => cache.Dispose();

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public async Task AfterDispose_EveryMemberThrows_EvenOnArgumentsItWouldTurnDown()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        var cache = TestCaches.Open(database.Open());
        cache.Dispose();
        var token = TestContext.Current.CancellationToken;

        // Act & Assert
        await FluentActions.Awaiting(() => cache.TryGet("id", "Store", token)).Should().ThrowAsync<ObjectDisposedException>();
        await FluentActions.Awaiting(() => cache.GetRawStrict("id", "Store", token)).Should().ThrowAsync<ObjectDisposedException>();
        await FluentActions.Awaiting(() => cache.Delete(string.Empty, "Store", token)).Should().ThrowAsync<ObjectDisposedException>();
        await FluentActions.Awaiting(() => cache.DeleteByPrefix(string.Empty, "Store", token)).Should().ThrowAsync<ObjectDisposedException>();
        await FluentActions.Awaiting(() => cache.ReplaceRaw(string.Empty, [], "Store", token)).Should().ThrowAsync<ObjectDisposedException>();
        await FluentActions.Awaiting(() => cache.SaveRawBatch([], "Store", token)).Should().ThrowAsync<ObjectDisposedException>();
        FluentActions.Invoking(() => cache.SaveRawSync("id", [1], "Store")).Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public async Task SharedDatabase_TwoServices_SeeEachOthersWrites()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        var sharedDb = database.Open();
        using var writer = TestCaches.Open(sharedDb);

        // Act
        using var reader = TestCaches.Open(sharedDb);

        // Assert
        (await writer.Save("shared", 7, "SharedStore", TestContext.Current.CancellationToken)).Should().BeTrue();

        var (found, value) = await reader.TryGet("shared", "SharedStore", TestContext.Current.CancellationToken);
        found.Should().BeTrue();
        value.Should().Be(7);
    }

    [Fact]
    public async Task SharedDatabase_DisposingOneService_LeavesDatabaseUsableByOther()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        using var database = TemporaryLiteDatabase.Create();
        var sharedDb = database.Open();
        using var survivor = TestCaches.Open(sharedDb);

        // Act
        var released = TestCaches.Open(sharedDb);

        // Assert
        (await released.Save("before", 1, "SharedStore", cancellationToken)).Should().BeTrue();

        released.Dispose();

        (await survivor.Save("after", 2, "SharedStore", cancellationToken)).Should().BeTrue();
        (await survivor.TryGet("before", "SharedStore", cancellationToken)).Value.Should().Be(1);
        (await survivor.TryGet("after", "SharedStore", cancellationToken)).Value.Should().Be(2);
    }

    [Fact]
    public async Task SaveAndTryGet_WithParallelAccess_RoundTripsEveryEntry()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();

        // Act
        using var cache = TestCaches.Open(database.Open());

        // Assert
        var tasks = Enumerable.Range(0, 20).Select(async index =>
        {
            var id = $"entry-{index}";
            (await cache.Save(id, index, "ParallelStore", TestContext.Current.CancellationToken)).Should().BeTrue();
            var (found, value) = await cache.TryGet(id, "ParallelStore", TestContext.Current.CancellationToken);
            found.Should().BeTrue();
            value.Should().Be(index);
        });

        await Task.WhenAll(tasks);
    }

    [Fact]
    public async Task Save_WhenTransformToBytesThrows_ReturnsFalseWithoutThrowing()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        using var cache = new LiteDbCacheService(new ThrowingTransformationManager(throwOnToBytes: true), database.Open());

        // Act
        var act = async () => await cache.Save("id", 42, "Store", TestContext.Current.CancellationToken);

        // Assert
        (await act.Should().NotThrowAsync()).Which.Should().BeFalse();
    }

    [Fact]
    public void SaveRawSync_WhenTransformToBytesThrows_ReturnsFalseWithoutThrowing()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        using var cache = new LiteDbCacheService(new ThrowingTransformationManager(throwOnToBytes: true), database.Open());

        // Act
        var act = () => cache.SaveRawSync("id", [1, 2, 3], "RawStore");

        // Assert
        act.Should().NotThrow().Which.Should().BeFalse();
    }

    [Fact]
    public async Task GetAll_WhenTransformFromBytesThrows_ReturnsRawBytesFallback()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        const string storeName = "FallbackStore";
        byte[] payload = [4, 5, 6];
        TestCaches.SeedRaw(database.Path, storeName, "raw", payload);

        using var cache = new LiteDbCacheService(new ThrowingTransformationManager(throwOnFromBytes: true), database.Open());

        // Act
        var entries = await cache.GetAll("", storeName, TestContext.Current.CancellationToken);

        // Assert
        entries.Should().ContainSingle()
            .Which.Should().BeEquivalentTo((Id: "raw", Entry: payload));
    }

    [Fact]
    public async Task GetByIds_WhenTransformFromBytesThrows_ReturnsRawBytesFallback()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        const string storeName = "FallbackStore";
        byte[] payload = [4, 5, 6];
        TestCaches.SeedRaw(database.Path, storeName, "raw", payload);

        using var cache = new LiteDbCacheService(new ThrowingTransformationManager(throwOnFromBytes: true), database.Open());

        // Act
        var entries = await cache.GetByIds(["raw"], storeName, TestContext.Current.CancellationToken);

        // Assert
        entries.Should().ContainSingle()
            .Which.Should().BeEquivalentTo((Id: "raw", Entry: payload));
    }

    private sealed class CountingTransformationManager : IDataTransformationManager
    {
        public int ReadCount { get; private set; }

        public byte[] TransformToBytes(object record) => throw new NotSupportedException();

        public object TransformFromBytes(byte[] bytes)
        {
            ReadCount++;
            return bytes;
        }
    }

    private sealed class EncryptionFailingOnCall(int failingCall) : IEncryptionService
    {
        private int _calls;

        public byte[] Encrypt(byte[] plainBytes) =>
            ++_calls == failingCall ? throw new InvalidOperationException("The row cannot be encrypted.") : plainBytes;

        public byte[] Decrypt(byte[] encryptedBytes) => encryptedBytes;
    }

    private sealed class ThrowingTransformationManager(bool throwOnToBytes = false, bool throwOnFromBytes = false)
        : IDataTransformationManager
    {
        public byte[] TransformToBytes(object record) =>
            throwOnToBytes ? throw new InvalidOperationException("transform-to-bytes failed") : [1, 2, 3];

        public object TransformFromBytes(byte[] bytes) =>
            throwOnFromBytes ? throw new InvalidOperationException("transform-from-bytes failed") : bytes;
    }

    private static DtoUser CreateUser(string id, string firstName) =>
        new()
        {
            Id = id,
            FirstName = firstName,
            LastName = "Lovelace",
            UserName = firstName.ToLowerInvariant(),
            Phone = "+123",
            Photo = new DtoPhoto { PhotoSrc = $"{id}.jpg" },
            AccessHash = "hash",
        };
}
