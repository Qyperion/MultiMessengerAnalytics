using System.Buffers;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>The bytes of a stream read ahead of a reader that walks it front to back, in an array from the shared pool
/// that grows only when the reader needs more of the stream at once than it holds. A byte order mark at the start of the
/// stream is passed over.</summary>
internal sealed class PooledReadBuffer : IDisposable
{
    public const int DefaultInitialSize = 64 * 1024;

    private static ReadOnlySpan<byte> Utf8Bom => [0xEF, 0xBB, 0xBF];

    private readonly Stream _stream;
    private byte[] _bytes;
    private int _start;
    private int _end;

    public PooledReadBuffer(Stream stream, int initialSize = DefaultInitialSize)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentOutOfRangeException.ThrowIfLessThan(initialSize, 1);

        _stream = stream;
        _bytes = ArrayPool<byte>.Shared.Rent(initialSize);
    }

    /// <summary>What is read ahead and not yet taken.</summary>
    public Span<byte> Unread => _bytes.AsSpan(_start, _end - _start);

    /// <inheritdoc cref="Unread"/>
    public ReadOnlyMemory<byte> UnreadMemory => _bytes.AsMemory(_start, _end - _start);

    public int UnreadLength => _end - _start;

    /// <summary>The stream gave its last byte.</summary>
    public bool IsEnded { get; private set; }

    /// <summary>Enough of the stream is read to tell whether it begins with a byte order mark; until then the reader
    /// reads nothing of it.</summary>
    public bool IsStartChecked { get; private set; }

    /// <summary>Hands the first <paramref name="count"/> unread bytes to the reader.</summary>
    public void Take(int count) => _start += count;

    /// <summary>Forgets the last <paramref name="count"/> unread bytes, which the reader passes over unread.</summary>
    public void Drop(int count) => _end -= count;

    /// <summary>Reads more of the stream after what is unread, growing the array when the unread bytes fill it.</summary>
    /// <returns>The bytes of a byte order mark passed over at the stream's start, which count as read.</returns>
    public async ValueTask<int> FillAsync(CancellationToken cancellationToken)
    {
        if (_start > 0)
        {
            Buffer.BlockCopy(_bytes, _start, _bytes, 0, _end - _start);
            _end -= _start;
            _start = 0;
        }

        if (_end == _bytes.Length)
            Grow();

        var read = await _stream.ReadAsync(_bytes.AsMemory(_end), cancellationToken).ConfigureAwait(false);
        if (read == 0)
            IsEnded = true;
        else
            _end += read;

        return !IsStartChecked && (_end >= Utf8Bom.Length || IsEnded) ? SkipByteOrderMark() : 0;
    }

    public void Dispose()
    {
        ArrayPool<byte>.Shared.Return(_bytes);
        _bytes = [];
        _start = 0;
        _end = 0;
    }

    private int SkipByteOrderMark()
    {
        IsStartChecked = true;
        if (!Unread.StartsWith(Utf8Bom))
            return 0;

        _start += Utf8Bom.Length;
        return Utf8Bom.Length;
    }

    private void Grow()
    {
        var larger = ArrayPool<byte>.Shared.Rent(checked(_bytes.Length * 2));
        Buffer.BlockCopy(_bytes, 0, larger, 0, _end);
        ArrayPool<byte>.Shared.Return(_bytes);
        _bytes = larger;
    }
}
