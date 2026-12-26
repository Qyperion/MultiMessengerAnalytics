using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;

using System.Collections.Concurrent;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>Pictures the provider draws for messages, each asked of it once: the circuit keeps the answer, and the
/// session's cache keeps a picture for the next circuit where photos are cached.</summary>
/// <param name="cacheKeyOf">The picture's key in <paramref name="storeName"/>.</param>
/// <param name="draw">Asks the provider for the picture of a message, by its conversation's peer and its id.</param>
internal sealed class MessagePictures<TKey>(
    ScopedAppState appState,
    string storeName,
    Func<TKey, string> cacheKeyOf,
    Func<TKey, string> subjectOf,
    Func<IDataProvider, DtoInputPeer, string, Task<byte[]>> draw)
    where TKey : notnull
{
    // A null answer is a message the provider could not draw; the circuit does not ask again.
    private readonly ConcurrentDictionary<TKey, Lazy<Task<string?>>> _pictures = new();

    private readonly CachedProviderBytes _cache = new(appState, storeName);

    /// <summary>The picture as a data URI.</summary>
    public Task<string?> Of(TKey key, MessagePlace place) =>
        _pictures.GetOrAdd(key, _ => new Lazy<Task<string?>>(() => LoadAsync(key, place))).Value;

    private async Task<string?> LoadAsync(TKey key, MessagePlace place)
    {
        if (appState.Services.DataProvider is not { } provider)
            return null;

        var cacheKey = cacheKeyOf(key);
        if (await _cache.GetAsync(cacheKey).ConfigureAwait(false) is { } cached)
            return cached.ToImageDataUri();

        if (appState.FindConversation(place.Kind, place.ConversationId) is not { } conversation)
        {
            // Not an answer about the message: the list may come, or come back, with its conversation.
            _pictures.TryRemove(key, out _);
            return null;
        }

        var bytes = await CachedProviderBytes
            .AskAsync(() => draw(provider, conversation.InputPeer, place.MessageId), subjectOf(key))
            .ConfigureAwait(false);
        if (bytes is not { Length: > 0 } || bytes.ToImageDataUri() is not { } picture)
            return null;

        await _cache.KeepAsync(cacheKey, bytes).ConfigureAwait(false);
        return picture;
    }
}
