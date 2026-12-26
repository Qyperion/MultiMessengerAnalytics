using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

public interface IGlobalSummaryStore
{
    Task<StoredChatSummary?> Get(DialogKind kind, string dialogId, CancellationToken cancellationToken = default);

    /// <summary>Ordered by dialog id, ordinal.</summary>
    Task<IReadOnlyList<StoredChatSummary>> GetAll(DialogKind kind, CancellationToken cancellationToken = default);

    Task<bool> Upsert(ChatSummary summary, DateTime summarizedAtUtc, CancellationToken cancellationToken = default);

    /// <returns>Whether there was a summary to remove.</returns>
    Task<bool> Remove(DialogKind kind, string dialogId, CancellationToken cancellationToken = default);

    Task<EmptyChatMark?> GetEmptyMark(DialogKind kind, string dialogId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EmptyChatMark>> GetEmptyMarks(DialogKind kind, CancellationToken cancellationToken = default);

    Task<bool> MarkEmpty(EmptyChatMark mark, CancellationToken cancellationToken = default);

    /// <returns>Whether there was a mark to remove.</returns>
    Task<bool> ForgetEmpty(DialogKind kind, string dialogId, CancellationToken cancellationToken = default);
}
