using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>
/// For workflow and provider objects that outlive their Blazor scope: each operation gets a fresh scope seeded with the
/// user, so AES cache encryption derives the same key without holding disposed scoped services.
/// </summary>
public sealed class UserScopedCacheService(IServiceScopeFactory scopeFactory, UserPrincipal? user) : ICacheService
{
    public Task<(bool Found, object? Value)> TryGet(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
        => WithCache(cache => cache.TryGet(cacheEntryId, storeName, cancellationToken));

    public Task<IReadOnlyList<(string Id, object Entry)>> GetAll(string idPrefix, string storeName, CancellationToken cancellationToken = default)
        => WithCache(cache => cache.GetAll(idPrefix, storeName, cancellationToken));

    public Task<IReadOnlyList<(string Id, object Entry)>> GetByIds(IReadOnlyList<string> cacheEntryIds, string storeName, CancellationToken cancellationToken = default)
        => WithCache(cache => cache.GetByIds(cacheEntryIds, storeName, cancellationToken));

    public Task<bool> Save(string cacheEntryId, object cacheEntry, string storeName, CancellationToken cancellationToken = default)
        => WithCache(cache => cache.Save(cacheEntryId, cacheEntry, storeName, cancellationToken));

    public Task<byte[]?> GetRaw(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
        => WithCache(cache => cache.GetRaw(cacheEntryId, storeName, cancellationToken));

    public Task<byte[]?> GetRawStrict(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
        => WithCache(cache => cache.GetRawStrict(cacheEntryId, storeName, cancellationToken));

    public Task<bool> SaveRaw(string cacheEntryId, byte[] data, string storeName, CancellationToken cancellationToken = default)
        => WithCache(cache => cache.SaveRaw(cacheEntryId, data, storeName, cancellationToken));

    public bool SaveRawSync(string cacheEntryId, byte[] data, string storeName)
    {
        using var scope = CreateUserScope();
        return scope.ServiceProvider.GetRequiredService<ICacheService>().SaveRawSync(cacheEntryId, data, storeName);
    }

    public Task<bool> SaveRawBatch(IReadOnlyList<(string Id, byte[] Data)> entries, string storeName, CancellationToken cancellationToken = default)
        => WithCache(cache => cache.SaveRawBatch(entries, storeName, cancellationToken));

    public Task<bool> ReplaceRaw(string idPrefix, IReadOnlyList<(string Id, byte[] Data)> entries, string storeName, CancellationToken cancellationToken = default)
        => WithCache(cache => cache.ReplaceRaw(idPrefix, entries, storeName, cancellationToken));

    public Task<bool> Delete(string cacheEntryId, string storeName, CancellationToken cancellationToken = default)
        => WithCache(cache => cache.Delete(cacheEntryId, storeName, cancellationToken));

    public Task DeleteByPrefix(string idPrefix, string storeName, CancellationToken cancellationToken = default)
        => WithCache(cache => cache.DeleteByPrefix(idPrefix, storeName, cancellationToken));

    public Task ClearAll(string storeName, CancellationToken cancellationToken = default)
        => WithCache(cache => cache.ClearAll(storeName, cancellationToken));

    public Task<IReadOnlyList<(string Id, ByteSize Size)>> GetEntrySizes(string idPrefix, string storeName, CancellationToken cancellationToken = default)
        => WithCache(cache => cache.GetEntrySizes(idPrefix, storeName, cancellationToken));

    public Task<IReadOnlyList<string>> GetIds(string idPrefix, string storeName, CancellationToken cancellationToken = default)
        => WithCache(cache => cache.GetIds(idPrefix, storeName, cancellationToken));

    private async Task<T> WithCache<T>(Func<ICacheService, Task<T>> operation)
    {
        using var scope = CreateUserScope();
        var cacheService = scope.ServiceProvider.GetRequiredService<ICacheService>();
        return await operation(cacheService).ConfigureAwait(false);
    }

    private async Task WithCache(Func<ICacheService, Task> operation)
    {
        using var scope = CreateUserScope();
        var cacheService = scope.ServiceProvider.GetRequiredService<ICacheService>();
        await operation(cacheService).ConfigureAwait(false);
    }

    private IServiceScope CreateUserScope()
    {
        var scope = scopeFactory.CreateScope();
        scope.ServiceProvider.GetRequiredService<IUserWrapper>().User = user;
        return scope;
    }
}
