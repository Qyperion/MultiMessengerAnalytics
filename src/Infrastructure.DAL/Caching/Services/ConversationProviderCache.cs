using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

/// <summary>Keys pass through unchanged, so the cache service must already be scoped to the session.</summary>
public class ConversationProviderCache(ICacheService cacheService) : IConversationProviderCache
{
    public Task<byte[]?> GetAuth(string key) => cacheService.GetRaw(key, CacheConstants.AuthStoreName);

    public Task SetAuth(string key, byte[] bytes) => cacheService.SaveRaw(key, bytes, CacheConstants.AuthStoreName);

    public void SetAuthSync(string key, byte[] bytes) => cacheService.SaveRawSync(key, bytes, CacheConstants.AuthStoreName);

    public Task<byte[]?> GetData(string key, CancellationToken cancellationToken = default) =>
        cacheService.GetRawStrict(key, CacheConstants.ProviderCorpusStoreName, cancellationToken);

    public Task<bool> SetData(IReadOnlyList<(string Key, byte[] Bytes)> rows, CancellationToken cancellationToken = default) =>
        cacheService.SaveRawBatch(rows, CacheConstants.ProviderCorpusStoreName, cancellationToken);

    public Task<IReadOnlyList<string>> GetDataKeys(string keyPrefix, CancellationToken cancellationToken = default) =>
        cacheService.GetIds(keyPrefix, CacheConstants.ProviderCorpusStoreName, cancellationToken);

    public Task DeleteData(string keyPrefix, CancellationToken cancellationToken = default) =>
        string.IsNullOrEmpty(keyPrefix)
            ? Task.CompletedTask
            : cacheService.DeleteByPrefix(keyPrefix, CacheConstants.ProviderCorpusStoreName, cancellationToken);
}
