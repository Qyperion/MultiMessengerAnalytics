using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Service;

public class WTelegramSessionStoreTests
{
    [Fact]
    public async Task CreateAsync_CachedBytes_LoadsSessionBytes()
    {
        // Arrange
        var cachedBytes = new byte[] { 1, 2, 3 };
        var cache = new RecordingCache { InitialBytes = cachedBytes };

        // Act
        var store = await WTelegramSessionStore.CreateAsync(cache);

        // Assert
        store.Length.Should().Be(3);
        var buffer = new byte[3];
        store.Read(buffer, 0, buffer.Length).Should().Be(3);
        buffer.Should().Equal(cachedBytes);
    }

    [Fact]
    public async Task Read_AdvancesPositionAndReturnsRemainingBytesOnly()
    {
        // Arrange
        var cache = new RecordingCache { InitialBytes = [1, 2, 3] };
        var store = await WTelegramSessionStore.CreateAsync(cache);
        var buffer = new byte[5];

        // Act
        var firstRead = store.Read(buffer, 0, 2);
        var secondRead = store.Read(buffer, 2, 3);

        // Assert
        firstRead.Should().Be(2);
        secondRead.Should().Be(1);
        buffer[..3].Should().Equal(1, 2, 3);
        store.Position.Should().Be(3);
    }

    [Fact]
    public async Task Seek_BeginCurrentAndEnd_UpdatePosition()
    {
        // Arrange
        var cache = new RecordingCache { InitialBytes = [1, 2, 3, 4, 5] };
        var store = await WTelegramSessionStore.CreateAsync(cache);

        // Act
        var fromBegin = store.Seek(2, SeekOrigin.Begin);
        var fromCurrent = store.Seek(1, SeekOrigin.Current);
        var fromEnd = store.Seek(-1, SeekOrigin.End);

        // Assert
        fromBegin.Should().Be(2);
        fromCurrent.Should().Be(3);
        fromEnd.Should().Be(4);
        store.Position.Should().Be(4);
    }

    [Fact]
    public async Task Write_AtCurrentPosition_OverwritesAndExtendsBuffer()
    {
        // Arrange
        var cache = new RecordingCache { InitialBytes = [1, 2, 3] };
        var store = await WTelegramSessionStore.CreateAsync(cache);
        store.Seek(1, SeekOrigin.Begin);

        // Act
        store.Write([9, 8, 7], 0, 3);

        // Assert
        store.Length.Should().Be(4);
        store.Seek(0, SeekOrigin.Begin);
        var buffer = new byte[4];
        store.Read(buffer, 0, buffer.Length).Should().Be(4);
        buffer.Should().Equal(1, 9, 8, 7);
    }

    [Fact]
    public async Task Flush_NonEmptySession_PersistsSnapshotThroughSyncCache()
    {
        // Arrange
        var cache = new RecordingCache();
        var store = await WTelegramSessionStore.CreateAsync(cache);
        store.Write([1, 2, 3], 0, 3);

        // Act
        store.Flush();

        // Assert
        cache.SyncWriteCount.Should().Be(1);
        cache.AsyncWriteCount.Should().Be(0);
        cache.LastSyncPayload.Should().Equal(1, 2, 3);
    }

    [Fact]
    public async Task Flush_EmptySession_DoesNotPersist()
    {
        // Arrange
        var cache = new RecordingCache();
        var store = await WTelegramSessionStore.CreateAsync(cache);

        // Act
        store.Flush();

        // Assert
        cache.SyncWriteCount.Should().Be(0);
    }

    [Fact]
    public async Task SetLength_PersistsThroughSyncPath()
    {
        // Arrange
        var cache = new RecordingCache();
        var store = await WTelegramSessionStore.CreateAsync(cache);

        // Act
        var bytes = new byte[] { 1, 2, 3, 4, 5 };
        store.Write(bytes, 0, bytes.Length);
        store.SetLength(bytes.Length);

        // Assert
        cache.SyncWriteCount.Should().BeGreaterThan(0, "SetLength must persist via the synchronous path");
        cache.AsyncWriteCount.Should().Be(0, "the async SetAuth path is reserved for the load-time path only");
        cache.LastSyncPayload.Should().Equal(bytes);
    }

    [Fact]
    public async Task SetLength_TruncatesBufferAndPersistsTruncatedBytes()
    {
        // Arrange
        var cache = new RecordingCache();
        var store = await WTelegramSessionStore.CreateAsync(cache);
        store.Write([1, 2, 3, 4, 5], 0, 5);

        // Act
        store.SetLength(3);

        // Assert
        store.Length.Should().Be(3);
        cache.LastSyncPayload.Should().Equal(1, 2, 3);
    }

    [Fact]
    public async Task SaveToCache_WhenCacheThrows_DoesNotThrow()
    {
        // Arrange
        var cache = new RecordingCache { ThrowOnSyncSave = true };
        var store = await WTelegramSessionStore.CreateAsync(cache);
        store.Write([1], 0, 1);

        // Act
        var act = () => store.Flush();

        // Assert
        act.Should().NotThrow();
        cache.SyncWriteCount.Should().Be(1);
    }

    [Fact]
    public async Task CreateAsync_WhenCacheLoadThrows_CreatesEmptyStore()
    {
        // Arrange
        var cache = new RecordingCache { ThrowOnLoad = true };

        // Act
        var store = await WTelegramSessionStore.CreateAsync(cache);

        // Assert
        store.Length.Should().Be(0);
    }

    [Fact]
    public async Task ConcurrentWrites_DoNotCorruptInternalBuffer()
    {
        // Arrange
        var cache = new RecordingCache();
        var store = await WTelegramSessionStore.CreateAsync(cache);

        const int concurrency = 16;
        const int chunkSize = 64;
        const int iterations = 50;
        var buffers = Enumerable.Range(0, concurrency)
            .Select(i => Enumerable.Repeat((byte)i, chunkSize).ToArray())
            .ToArray();

        var cancellationToken = TestContext.Current.CancellationToken;
        var startGate = new TaskCompletionSource();
        var tasks = buffers.Select(buf => Task.Run(async () =>
        {
            await startGate.Task.WaitAsync(cancellationToken);
            for (int j = 0; j < iterations; j++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                store.Seek(0, SeekOrigin.End);
                store.Write(buf, 0, buf.Length);
            }
        }, cancellationToken)).ToArray();

        // Act
        startGate.SetResult();
        await Task.WhenAll(tasks);

        // Assert
        store.Length.Should().Be(concurrency * iterations * chunkSize,
            "every byte from every concurrent writer must be appended without loss");
    }

    private sealed class RecordingCache : IConversationProviderCache
    {
        private readonly Lock _sync = new();
        private byte[] _lastSyncPayload = [];
        private int _syncWriteCount;
        private int _asyncWriteCount;

        public byte[]? InitialBytes { get; init; }
        public bool ThrowOnLoad { get; init; }
        public bool ThrowOnSyncSave { get; init; }

        public int SyncWriteCount
        {
            get { lock (_sync) return _syncWriteCount; }
        }

        public int AsyncWriteCount
        {
            get { lock (_sync) return _asyncWriteCount; }
        }

        public byte[] LastSyncPayload
        {
            get { lock (_sync) return _lastSyncPayload; }
        }

        public Task<byte[]?> GetAuth(string key)
        {
            if (ThrowOnLoad)
                throw new InvalidOperationException("load failed");

            return Task.FromResult(InitialBytes);
        }

        public Task SetAuth(string key, byte[] bytes)
        {
            lock (_sync)
                _asyncWriteCount++;
            return Task.CompletedTask;
        }

        public void SetAuthSync(string key, byte[] bytes)
        {
            lock (_sync)
            {
                _syncWriteCount++;
                _lastSyncPayload = bytes;
            }

            if (ThrowOnSyncSave)
                throw new InvalidOperationException("save failed");
        }

        public Task<byte[]?> GetData(string key, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> SetData(IReadOnlyList<(string Key, byte[] Bytes)> rows, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> GetDataKeys(string keyPrefix, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DeleteData(string keyPrefix, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
