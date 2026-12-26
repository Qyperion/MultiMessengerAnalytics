using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>The cache is the unscoped one, so the summaries of every account signed in here count.</summary>
public sealed class StorageUsageReader(IDataFolder dataFolder, ICacheService cache)
{
    public Task<StorageUsage> ReadAsync(CancellationToken cancellationToken = default) => Task.Run(async () =>
    {
        var files = dataFolder.MeasureFiles();

        var summaries = ByteSize.Zero;
        foreach (var (_, storeName) in CacheConstants.SummaryStores)
            summaries += await SizeOfAsync(storeName, cancellationToken).ConfigureAwait(false);

        var importedExports = await SizeOfAsync(CacheConstants.ProviderCorpusStoreName, cancellationToken).ConfigureAwait(false);
        return StorageUsage.Of(files, summaries, importedExports);
    }, cancellationToken);

    private async Task<ByteSize> SizeOfAsync(string storeName, CancellationToken cancellationToken)
    {
        var total = ByteSize.Zero;
        foreach (var (_, size) in await cache.GetEntrySizes(string.Empty, storeName, cancellationToken).ConfigureAwait(false))
            total += size;
        return total;
    }
}
