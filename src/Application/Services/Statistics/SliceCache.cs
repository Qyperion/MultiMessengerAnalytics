using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using System.Diagnostics.CodeAnalysis;

namespace MultiMessengerAnalytics.Application.Services.Statistics;

internal sealed class SliceCache(int capacity)
{
    // No key part can contain it, so the key is unambiguous.
    private const char KeySeparator = ' ';

    private readonly Lock _lock = new();
    private readonly LinkedList<CacheEntry> _lru = [];

    public static string KeyOf(params object[] parts) => string.Join(KeySeparator, parts);

    /// <summary>An empty slice is cheap to re-detect, so only real slices are cached.</summary>
    public async Task<DialogAnalysisResult?> GetOrBuildAsync(
        string key, Func<DialogAnalysisResult?> build, CancellationToken cancellationToken)
    {
        if (TryGetCached(key, out var cached))
            return cached;

        var slice = await Task.Run(build, cancellationToken).ConfigureAwait(false);

        if (slice is not null)
            Store(key, slice);

        return slice;
    }

    private bool TryGetCached(string key, [MaybeNullWhen(false)] out DialogAnalysisResult value)
    {
        lock (_lock)
        {
            var node = FindNode(key);
            if (node is null)
            {
                value = null;
                return false;
            }

            _lru.Remove(node);
            _lru.AddFirst(node);
            value = node.Value.Value;
            return true;
        }
    }

    private void Store(string key, DialogAnalysisResult value)
    {
        lock (_lock)
        {
            if (FindNode(key) is { } existing)
                _lru.Remove(existing);

            _lru.AddFirst(new CacheEntry(key, value));

            while (_lru.Count > capacity)
                _lru.RemoveLast();
        }
    }

    private LinkedListNode<CacheEntry>? FindNode(string key)
    {
        for (var node = _lru.First; node is not null; node = node.Next)
            if (string.Equals(node.Value.Key, key, StringComparison.Ordinal))
                return node;
        return null;
    }

    private readonly record struct CacheEntry(string Key, DialogAnalysisResult Value);
}
