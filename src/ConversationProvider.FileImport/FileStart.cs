using System.Buffers;
using System.Text.Unicode;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>The first bytes of a file, looked at before it is read, and the file from its start again: an upload
/// can be read only once, front to back.</summary>
public sealed class FileStart
{
    private FileStart(ReadOnlyMemory<byte> bytes, bool isWholeFile, Stream file)
    {
        Bytes = bytes;
        IsWholeFile = isWholeFile;
        File = file;
    }

    public ReadOnlyMemory<byte> Bytes { get; }

    /// <summary>The file is shorter than what was looked at: <see cref="Bytes"/> are all of it.</summary>
    public bool IsWholeFile { get; }

    /// <summary>The file from its start, <see cref="Bytes"/> included.</summary>
    public Stream File { get; }

    /// <summary>UTF-8 without a zero byte; a character cut at the end of what was looked at is still text.</summary>
    public bool IsText
    {
        get
        {
            var start = Bytes.Span;
            if (start.Contains((byte)0))
                return false;

            var characters = ArrayPool<char>.Shared.Rent(start.Length);
            try
            {
                var status = Utf8.ToUtf16(start, characters, out _, out _, replaceInvalidSequences: false, isFinalBlock: IsWholeFile);
                return status is OperationStatus.Done or OperationStatus.NeedMoreData;
            }
            finally
            {
                ArrayPool<char>.Shared.Return(characters);
            }
        }
    }

    public static async Task<FileStart> ReadAsync(Stream stream, int length, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 1);

        var start = new byte[length];
        var read = await stream.ReadAtLeastAsync(start, length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
        var bytes = start.AsMemory(0, read);
        return new FileStart(bytes, isWholeFile: read < length, new ResumedStream(bytes, stream));
    }

    /// <summary>The bytes already read, then the rest of the stream.</summary>
    private sealed class ResumedStream(ReadOnlyMemory<byte> start, Stream rest) : ForwardOnlyReadStream
    {
        private ReadOnlyMemory<byte> _start = start;
        private long _position;

        public override long Position
        {
            get => _position;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            var read = _start.IsEmpty ? rest.Read(buffer) : TakeStart(buffer);
            _position += read;
            return read;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = _start.IsEmpty ? await rest.ReadAsync(buffer, cancellationToken).ConfigureAwait(false) : TakeStart(buffer.Span);
            _position += read;
            return read;
        }

        private int TakeStart(Span<byte> buffer)
        {
            var count = Math.Min(buffer.Length, _start.Length);
            _start.Span[..count].CopyTo(buffer);
            _start = _start[count..];
            return count;
        }
    }
}
