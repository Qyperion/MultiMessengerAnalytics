using Serilog;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

/// <summary>WTelegramClient calls the stream from its own workers, so state is locked and saving goes through the
/// synchronous <see cref="IConversationProviderCache.SetAuthSync"/>: blocking on a Task there could deadlock.</summary>
public sealed class WTelegramSessionStore : Stream
{
    // Saved sessions are found by this key, so the value never changes.
    internal const string SessionCacheKey = "telegramSession:wtelegram";

    private readonly IConversationProviderCache _conversationProviderCache;
    private readonly Lock _sync = new();
    private byte[] _data;
    private int _position;
    private bool _isDisposed;

    private WTelegramSessionStore(IConversationProviderCache conversationProviderCache)
    {
        ArgumentNullException.ThrowIfNull(conversationProviderCache);

        _conversationProviderCache = conversationProviderCache;
        _data = [];
        _position = 0;
    }

    public static async Task<WTelegramSessionStore> CreateAsync(IConversationProviderCache conversationProviderCache)
    {
        var store = new WTelegramSessionStore(conversationProviderCache);
        await store.LoadSessionAsync().ConfigureAwait(false);
        return store;
    }

    public override bool CanRead => true;
    public override bool CanWrite => true;
    public override bool CanSeek => true;

    public override long Length
    {
        get
        {
            lock (_sync)
                return _data.Length;
        }
    }

    public override long Position
    {
        get
        {
            lock (_sync)
                return _position;
        }
        set
        {
            lock (_sync)
                _position = (int)value;
        }
    }

    private async Task LoadSessionAsync()
    {
        try
        {
            var bytes = await _conversationProviderCache.GetAuth(SessionCacheKey).ConfigureAwait(false);

            if (bytes is { Length: > 0 })
            {
                using (_sync.EnterScope())
                    _data = bytes;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to load Telegram session from cache");
        }
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        lock (_sync)
        {
            int bytesToRead = Math.Min(count, _data.Length - _position);
            if (bytesToRead <= 0)
                return 0;

            Array.Copy(_data, _position, buffer, offset, bytesToRead);
            _position += bytesToRead;
            return bytesToRead;
        }
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        lock (_sync)
        {
            int requiredLength = _position + count;
            if (requiredLength > _data.Length)
                Array.Resize(ref _data, requiredLength);

            Array.Copy(buffer, offset, _data, _position, count);
            _position += count;
        }
    }

    private void SaveToCache()
    {
        byte[] snapshot;
        lock (_sync)
        {
            snapshot = new byte[_data.Length];
            Array.Copy(_data, snapshot, _data.Length);
        }

        try
        {
            _conversationProviderCache.SetAuthSync(SessionCacheKey, snapshot);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to save Telegram session to cache ({Length} bytes)", snapshot.Length);
        }
    }

    public override void Flush()
    {
        bool shouldSave;
        lock (_sync)
            shouldSave = _data.Length > 0;

        if (shouldSave)
            SaveToCache();
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        lock (_sync)
        {
            _position = origin switch
            {
                SeekOrigin.Begin => (int)offset,
                SeekOrigin.Current => _position + (int)offset,
                SeekOrigin.End => _data.Length + (int)offset,
                _ => _position
            };
            return _position;
        }
    }

    public override void SetLength(long value)
    {
        lock (_sync)
            Array.Resize(ref _data, (int)value);

        // WTelegram calls SetLength last in Session.Save, after Write, so the data is at its final size.
        SaveToCache();
    }

    protected override void Dispose(bool disposing)
    {
        if (!_isDisposed)
        {
            if (disposing)
                Flush();

            _isDisposed = true;
        }

        base.Dispose(disposing);
    }
}
