using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

/// <summary>The circuit's cache is assigned only after sign-in; resolving it eagerly would capture null.</summary>
public sealed class GlobalSummaryStore(Func<ICacheService?> cacheServiceAccessor) : IGlobalSummaryStore
{
    private ICacheService Cache => cacheServiceAccessor()
        ?? throw new InvalidOperationException("The summary store requires the authenticated circuit cache, which is not available yet.");

    public async Task<StoredChatSummary?> Get(DialogKind kind, string dialogId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(dialogId);

        var (found, value) = await Cache.TryGet(dialogId, CacheConstants.SummaryStoreOf(kind), cancellationToken).ConfigureAwait(false);
        return found && value is CachedChatSummary cached ? cached.ToStored() : null;
    }

    public async Task<IReadOnlyList<StoredChatSummary>> GetAll(DialogKind kind, CancellationToken cancellationToken = default)
    {
        var entries = await Cache.GetAll(string.Empty, CacheConstants.SummaryStoreOf(kind), cancellationToken).ConfigureAwait(false);
        return entries
            .Select(entry => entry.Entry)
            .OfType<CachedChatSummary>()
            .Select(cached => cached.ToStored())
            .OrderBy(stored => stored.Summary.DialogId, StringComparer.Ordinal)
            .ToList();
    }

    public Task<bool> Upsert(ChatSummary summary, DateTime summarizedAtUtc, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(summary);

        var cached = CachedChatSummary.FromSummary(summary, summarizedAtUtc);
        return Cache.Save(summary.DialogId, cached, CacheConstants.SummaryStoreOf(summary.DialogKind), cancellationToken);
    }

    public Task<bool> Remove(DialogKind kind, string dialogId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(dialogId);

        return Cache.Delete(dialogId, CacheConstants.SummaryStoreOf(kind), cancellationToken);
    }

    public async Task<EmptyChatMark?> GetEmptyMark(DialogKind kind, string dialogId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(dialogId);

        var (found, value) = await Cache.TryGet(EmptyChatKey(kind, dialogId), CacheConstants.EmptyChatsStoreName, cancellationToken).ConfigureAwait(false);
        return found && value is CachedEmptyChat cached ? cached.ToMark() : null;
    }

    public async Task<IReadOnlyList<EmptyChatMark>> GetEmptyMarks(DialogKind kind, CancellationToken cancellationToken = default)
    {
        var entries = await Cache.GetAll(EmptyChatKey(kind, string.Empty), CacheConstants.EmptyChatsStoreName, cancellationToken).ConfigureAwait(false);
        return [.. entries.Select(entry => entry.Entry).OfType<CachedEmptyChat>().Select(cached => cached.ToMark())];
    }

    public Task<bool> MarkEmpty(EmptyChatMark mark, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mark);
        ArgumentException.ThrowIfNullOrEmpty(mark.DialogId, nameof(mark));

        return Cache.Save(
            EmptyChatKey(mark.DialogKind, mark.DialogId), CachedEmptyChat.FromMark(mark), CacheConstants.EmptyChatsStoreName, cancellationToken);
    }

    public Task<bool> ForgetEmpty(DialogKind kind, string dialogId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(dialogId);

        return Cache.Delete(EmptyChatKey(kind, dialogId), CacheConstants.EmptyChatsStoreName, cancellationToken);
    }

    private static string EmptyChatKey(DialogKind kind, string dialogId) => CacheConstants.EmptyChatKey(kind, dialogId);
}
