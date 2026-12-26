using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>Default (all null): not scouted, so new messages go unseen until the next authoritative load.</summary>
public readonly record struct ScoutedSignal(string? LastMessageId, DateTime? LastMessageDate, string? ContentStamp)
{
    public static ScoutedSignal Of(IConversationSource conversation, ScopedAppState appState) =>
        new(conversation.LastMessageId, appState.ToDisplayTime(conversation.LastMessageDate), conversation.ContentStamp);
}

public sealed class GlobalFreshness
{
    public delegate SummaryStaleness StalenessClassifier(
        ChatSummary summary, SummaryBasis currentBasis, string? scoutedLastMessageId, DateTime? scoutedLastMessageDate, string? scoutedContentStamp);

    public static readonly GlobalFreshness Empty = new([], [], 0);

    private GlobalFreshness(
        IReadOnlyList<GlobalChatSelection> needsDownload,
        IReadOnlyList<GlobalChatSelection> needsRecompute,
        int summaryCount)
    {
        NeedsDownload = needsDownload;
        NeedsRecompute = needsRecompute;
        SummaryCount = summaryCount;
    }

    public IReadOnlyList<GlobalChatSelection> NeedsDownload { get; }

    /// <summary>Older settings, schema or time zone; a chat whose messages are not cached downloads again.</summary>
    public IReadOnlyList<GlobalChatSelection> NeedsRecompute { get; }

    public int SummaryCount { get; }

    public bool HasSummaries => SummaryCount > 0;
    public int NeedsDownloadCount => NeedsDownload.Count;
    public int NeedsRecomputeCount => NeedsRecompute.Count;
    public bool HasStale => NeedsDownloadCount > 0 || NeedsRecomputeCount > 0;

    public static GlobalFreshness Compute(
        IReadOnlyList<StoredChatSummary> stored,
        IReadOnlyDictionary<string, ScoutedSignal> scoutedById,
        SummaryBasis currentBasis,
        StalenessClassifier classifier)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(scoutedById);
        ArgumentNullException.ThrowIfNull(classifier);

        var needsDownload = new List<GlobalChatSelection>();
        var needsRecompute = new List<GlobalChatSelection>();

        foreach (var item in stored)
        {
            var summary = item.Summary;
            scoutedById.TryGetValue(summary.DialogId ?? string.Empty, out var signal);

            switch (classifier(summary, currentBasis, signal.LastMessageId, signal.LastMessageDate, signal.ContentStamp))
            {
                case SummaryStaleness.NeedsDownload:
                    needsDownload.Add(SelectionOf(summary));
                    break;
                case SummaryStaleness.NeedsRecompute:
                    needsRecompute.Add(SelectionOf(summary));
                    break;
            }
        }

        return new GlobalFreshness(needsDownload, needsRecompute, stored.Count);
    }

    private static GlobalChatSelection SelectionOf(ChatSummary summary) =>
        new() { Kind = summary.DialogKind.ToConversationKind(), Id = summary.DialogId };
}
