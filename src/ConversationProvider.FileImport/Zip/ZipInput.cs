namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Zip;

/// <summary>The archive's bytes as they arrive, read only asynchronously: a request body allows nothing else.</summary>
internal sealed class ZipInput(Stream stream, int bufferSize)
{
    private readonly byte[] _buffer = new byte[bufferSize];
    private int _offset;
    private int _count;

    public long Position { get; private set; }

    /// <summary>Arrived and not yet passed.</summary>
    public int BufferedLength => _count;

    /// <returns><see langword="false"/> when the stream ends before <paramref name="length"/> bytes are buffered.</returns>
    public async ValueTask<bool> EnsureAsync(int length, CancellationToken cancellationToken)
    {
        if (_count >= length)
            return true;

        if (_offset > 0)
        {
            Buffer.BlockCopy(_buffer, _offset, _buffer, 0, _count);
            _offset = 0;
        }

        while (_count < length)
        {
            var read = await stream.ReadAsync(_buffer.AsMemory(_count), cancellationToken).ConfigureAwait(false);
            if (read == 0)
                return false;

            _count += read;
        }

        return true;
    }

    public ReadOnlySpan<byte> Peek(int length) => _buffer.AsSpan(_offset, length);

    public void Advance(int length)
    {
        _offset += length;
        _count -= length;
        Position += length;
    }

    /// <returns>0 only at the stream's end.</returns>
    public async ValueTask<int> ReadAsync(Memory<byte> destination, CancellationToken cancellationToken)
    {
        if (destination.IsEmpty)
            return 0;

        if (_count == 0)
        {
            if (destination.Length >= _buffer.Length)
            {
                var direct = await stream.ReadAsync(destination, cancellationToken).ConfigureAwait(false);
                Position += direct;
                return direct;
            }

            _offset = 0;
            _count = await stream.ReadAsync(_buffer, cancellationToken).ConfigureAwait(false);
            if (_count == 0)
                return 0;
        }

        var length = Math.Min(_count, destination.Length);
        _buffer.AsMemory(_offset, length).CopyTo(destination);
        Advance(length);
        return length;
    }

    /// <returns><see langword="false"/> when the stream ends first.</returns>
    public async ValueTask<bool> SkipAsync(long length, CancellationToken cancellationToken)
    {
        while (length > 0)
        {
            if (_count == 0)
            {
                _offset = 0;
                _count = await stream.ReadAsync(_buffer, cancellationToken).ConfigureAwait(false);
                if (_count == 0)
                    return false;
            }

            var skipped = (int)Math.Min(_count, length);
            Advance(skipped);
            length -= skipped;
        }

        return true;
    }
}
