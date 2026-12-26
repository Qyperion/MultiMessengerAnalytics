using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;

using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>The pictures of stickers and the titles of their packs. Each is asked of the provider once: the circuit
/// keeps the answer, and the session's cache keeps it for the next circuit where photos are cached.</summary>
public sealed class StickerArt(ScopedAppState appState)
{
    private const string PictureKeyPrefix = "picture:";
    private const string PackKeyPrefix = "pack:";

    private readonly MessagePictures<long> _pictures = new(
        appState,
        CacheConstants.StickersStoreName,
        stickerId => PictureKeyPrefix + stickerId.ToString(CultureInfo.InvariantCulture),
        stickerId => $"sticker {stickerId}",
        (provider, peer, messageId) => provider.GetStickerPreview(peer, messageId));

    // A null answer is a pack the provider could not name; it is not asked again.
    private readonly ConcurrentDictionary<long, Lazy<Task<string?>>> _packTitles = new();

    private readonly CachedProviderBytes _cache = new(appState, CacheConstants.StickersStoreName);

    /// <summary>Without it a sticker is shown by its emoji and a pack has no title.</summary>
    public bool IsOffered => appState.Services.Has(ProviderCapabilities.StickerPictures);

    /// <summary>The sticker as a data URI.</summary>
    public Task<string?> PictureOf(long stickerId, MessagePlace place) =>
        IsOffered ? _pictures.Of(stickerId, place) : Task.FromResult<string?>(null);

    public Task<string?> PackTitleOf(long setId, long accessHash) =>
        _packTitles.GetOrAdd(setId, _ => new Lazy<Task<string?>>(() => LoadPackTitleAsync(setId, accessHash))).Value;

    private async Task<string?> LoadPackTitleAsync(long setId, long accessHash)
    {
        if (!IsOffered || appState.Services.DataProvider is not { } provider)
            return null;

        var key = PackKeyPrefix + setId.ToString(CultureInfo.InvariantCulture);
        if (await _cache.GetAsync(key).ConfigureAwait(false) is { } cached)
            return Encoding.UTF8.GetString(cached);

        var title = await CachedProviderBytes
            .AskAsync(() => provider.GetStickerSetTitle(setId, accessHash), $"sticker pack {setId}")
            .ConfigureAwait(false);
        if (string.IsNullOrEmpty(title))
            return null;

        await _cache.KeepAsync(key, Encoding.UTF8.GetBytes(title)).ConfigureAwait(false);
        return title;
    }
}
