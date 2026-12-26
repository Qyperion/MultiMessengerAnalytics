using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>Shared by the picker's estimate and the run's ETA, so both measure against the same figure.</summary>
public static class GlobalDownloadVolume
{
    public static int CachedMessages(CachedMessagesManifest cachedBase, int? scoutedCount) =>
        scoutedCount is { } scouted ? Math.Min(cachedBase.MessageCount, scouted) : cachedBase.MessageCount;

    public static int MessagesToDownload(int? scoutedCount, int cachedMessages) =>
        Math.Max(0, (scoutedCount ?? 0) - cachedMessages);

    /// <summary>A history request returns one chunk at most, so a single new message still costs one.</summary>
    public static long Requests(long messagesToDownload) =>
        (messagesToDownload + DialogLoadingWorkflow.MessageChunkSize - 1) / DialogLoadingWorkflow.MessageChunkSize;

    /// <param name="cachedBase">Null also for a cache of another schema, which the loader discards.</param>
    public static int ForRoute(GlobalChatRoute route, int? scoutedCount, CachedMessagesManifest? cachedBase)
    {
        if (route == GlobalChatRoute.Skip)
            return 0;
        if (cachedBase is null)
            return MessagesToDownload(scoutedCount, cachedMessages: 0);
        if (route == GlobalChatRoute.Recompute)
            return 0;

        return MessagesToDownload(scoutedCount, CachedMessages(cachedBase, scoutedCount));
    }
}
