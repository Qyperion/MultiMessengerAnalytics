using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class UserScopedCacheServiceTests
{
    [Fact]
    public async Task TryGet_UsesFreshCacheScopeSeededWithCapturedUser()
    {
        // Arrange
        RecordingCache.Reset();
        var services = new ServiceCollection();
        services.AddScoped<IUserWrapper, UserWrapper>();
        services.AddScoped<ICacheService, RecordingCache>();
        var provider = services.BuildServiceProvider(validateScopes: true);
        var user = CreateUser("cache-key-1");
        var cache = new UserScopedCacheService(provider.GetRequiredService<IServiceScopeFactory>(), user);

        await cache.TryGet("entry", "Store", TestContext.Current.CancellationToken);

        // Act
        await cache.Save("entry", 42, "Store", TestContext.Current.CancellationToken);

        // Assert
        RecordingCache.CapturedKeys.Should().Equal("cache-key-1", "cache-key-1");
        RecordingCache.DisposeCount.Should().Be(2, "each proxy operation should dispose its short-lived cache scope");
    }

    private static UserPrincipal CreateUser(string decryptionKey)
    {
        return new UserPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Sid, Guid.NewGuid().ToString()),
            new Claim(CustomClaimTypes.DecryptionKey, decryptionKey),
        ],
        authenticationType: "UnitTests"));
    }

    private sealed class RecordingCache(IUserWrapper userWrapper) : ICacheService, IDisposable
    {
        private static readonly Lock Sync = new();
        private static readonly List<string> Keys = [];
        private static int _disposeCount;

        private readonly string _key = userWrapper.User!.DecryptionKey ?? string.Empty;

        public static IReadOnlyList<string> CapturedKeys
        {
            get { lock (Sync) return [.. Keys]; }
        }

        public static int DisposeCount
        {
            get { lock (Sync) return _disposeCount; }
        }

        public static void Reset()
        {
            lock (Sync)
            {
                Keys.Clear();
                _disposeCount = 0;
            }
        }

        public Task<(bool Found, object? Value)> TryGet(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
        {
            RecordKey();
            return Task.FromResult<(bool, object?)>((false, null));
        }

        public Task<IReadOnlyList<(string Id, object Entry)>> GetAll(string idPrefix, string storeName, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<(string Id, object Entry)>>([]);

        public Task<IReadOnlyList<(string Id, object Entry)>> GetByIds(IReadOnlyList<string> cacheEntryIds, string storeName, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<(string Id, object Entry)>>([]);

        public Task<bool> Save(string cacheEntryId, object cacheEntry, string storeName, CancellationToken cancellationToken = default)
        {
            RecordKey();
            return Task.FromResult(true);
        }

        public Task<byte[]?> GetRaw(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
            => Task.FromResult<byte[]?>([]);

        public Task<byte[]?> GetRawStrict(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
            => Task.FromResult<byte[]?>([]);

        public Task<bool> SaveRaw(string cacheEntryId, byte[] data, string storeName, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public bool SaveRawSync(string cacheEntryId, byte[] data, string storeName) => true;

        public Task<bool> SaveRawBatch(IReadOnlyList<(string Id, byte[] Data)> entries, string storeName, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public Task<bool> ReplaceRaw(string idPrefix, IReadOnlyList<(string Id, byte[] Data)> entries, string storeName, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public Task<bool> Delete(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
        {
            RecordKey();
            return Task.FromResult(true);
        }

        public Task DeleteByPrefix(string idPrefix, string storeName, CancellationToken cancellationToken = default)
        {
            RecordKey();
            return Task.CompletedTask;
        }

        public Task ClearAll(string storeName, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<(string Id, ByteSize Size)>> GetEntrySizes(string idPrefix, string storeName, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<(string Id, ByteSize Size)>>([]);

        public Task<IReadOnlyList<string>> GetIds(string idPrefix, string storeName, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<string>>([]);

        public void Dispose()
        {
            lock (Sync)
                _disposeCount++;
        }

        private void RecordKey()
        {
            lock (Sync)
                Keys.Add(_key);
        }
    }
}
