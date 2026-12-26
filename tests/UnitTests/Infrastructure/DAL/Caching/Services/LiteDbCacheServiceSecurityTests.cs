using AwesomeAssertions;

using LiteDB;

using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Encryption;
using MultiMessengerAnalytics.Infrastructure.DAL.Extensions;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Security.Claims;
using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.Caching.Services;

public class LiteDbCacheServiceSecurityTests
{
    [Fact]
    public async Task TryGet_WithUnknownMetadataType_ReturnsCacheMiss()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        const string storeName = "PoisonedStore";
        var cacheEntryId = "poisoned";
        var unknownTypePayload = CreateMetadataPayload("System.Text.StringBuilder, System.Private.CoreLib", [1, 2, 3]);

        TestCaches.SeedRaw(database.Path, storeName, cacheEntryId, unknownTypePayload);

        using var cache = CreateCache(database.Open());

        // Act
        var (found, value) = await cache.TryGet(cacheEntryId, storeName, TestContext.Current.CancellationToken);

        // Assert
        found.Should().BeFalse();
        value.Should().BeNull();
    }

    [Fact]
    public async Task SaveAndTryGet_RoundTripsKnownTypeThroughEncryptedCache()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        const string storeName = "KnownTypeStore";
        using var cache = CreateCache(database.Open());

        await cache.Save("message-count", 42, storeName, TestContext.Current.CancellationToken);

        // Act
        var (found, value) = await cache.TryGet("message-count", storeName, TestContext.Current.CancellationToken);

        // Assert
        found.Should().BeTrue();
        value.Should().Be(42);
    }

    [Fact]
    public async Task SaveRaw_StoresTelegramSessionBytesEncryptedOnDisk()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        const string storeName = "RawStore";
        var cacheEntryId = "telegramSession:wtelegram";
        var sessionBytes = Encoding.UTF8.GetBytes("telegram-session-secret");

        // Act
        using var cache = CreateCache(database.Open());

        // Assert
        cache.SaveRawSync(cacheEntryId, sessionBytes, storeName).Should().BeTrue();

        var storedBytes = TestCaches.ReadRaw(database.Path, storeName, cacheEntryId);
        storedBytes.Should().NotEqual(sessionBytes);
        ContainsSubsequence(storedBytes, sessionBytes).Should().BeFalse();

        var restoredBytes = await cache.GetRaw(cacheEntryId, storeName, TestContext.Current.CancellationToken);
        restoredBytes.Should().Equal(sessionBytes);
    }

    [Fact]
    public async Task TryGet_AfterProcessRestart_ReadsEntrySavedByThePreviousProcess()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        const string storeName = "RestartStore";
        using (var previousProcessCache = CreateCache(database.Open(), keyCache: new AesKeyCache()))
            await previousProcessCache.Save("message-count", 42, storeName, TestContext.Current.CancellationToken);

        using var cache = CreateCache(database.Open(), keyCache: new AesKeyCache());

        // Act
        var (found, value) = await cache.TryGet("message-count", storeName, TestContext.Current.CancellationToken);

        // Assert
        found.Should().BeTrue();
        value.Should().Be(42);
    }

    [Fact]
    public async Task TryGet_EntrySavedUnderAnotherSessionKey_ReturnsCacheMiss()
    {
        // Arrange
        using var database = TemporaryLiteDatabase.Create();
        const string storeName = "SharedStore";
        var keyCache = new AesKeyCache();
        using var ownerCache = CreateCache(database.Open(), "owner-session-key", keyCache);
        await ownerCache.Save("message-count", 42, storeName, TestContext.Current.CancellationToken);

        using var otherSessionCache = CreateCache(database.Open(), "other-session-key", keyCache);

        // Act
        var (found, value) = await otherSessionCache.TryGet("message-count", storeName, TestContext.Current.CancellationToken);

        // Assert
        found.Should().BeFalse();
        value.Should().BeNull();
    }

    private static LiteDbCacheService CreateCache(
        LiteDatabase sharedDatabase, string decryptionKey = "unit-test-decryption-key", AesKeyCache? keyCache = null)
    {
        var userWrapper = new UserWrapper
        {
            User = new UserPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Sid, Guid.NewGuid().ToString()),
                new Claim(CustomClaimTypes.DecryptionKey, decryptionKey),
            ],
            authenticationType: "UnitTests")),
        };

        return TestCaches.Open(sharedDatabase, new AesEncryptionService(userWrapper, keyCache ?? new AesKeyCache()));
    }

    private static byte[] CreateMetadataPayload(string typeName, byte[] payload)
    {
        var typeBytes = Encoding.UTF8.GetBytes(typeName);
        return
        [
            .. BytesConvertExtensions.IntToBytes(1),
            .. BytesConvertExtensions.IntToBytes(typeBytes.Length),
            .. typeBytes,
            .. payload,
        ];
    }

    private static bool ContainsSubsequence(byte[] bytes, byte[] sequence)
    {
        for (var i = 0; i <= bytes.Length - sequence.Length; i++)
        {
            if (bytes.AsSpan(i, sequence.Length).SequenceEqual(sequence))
                return true;
        }

        return false;
    }
}
