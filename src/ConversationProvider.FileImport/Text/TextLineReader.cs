using System.Text;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Text;

/// <summary>Reads a UTF-8 text front to back, one line at a time, holding no more of it than the line it reads. A byte
/// order mark at the start is passed over; bytes that are not UTF-8 read as U+FFFD. Of a line longer than the reader
/// holds only the start is kept: the rest is passed over as it arrives.</summary>
/// <remarks>Unlike <see cref="Json.JsonLinesReader"/>, which turns a line it cannot hold down whole, a text keeps what
/// it can of one.</remarks>
public sealed class TextLineReader : IDisposable
{
    // No line of a chat's text comes near it: the longest seen, a picture WhatsApp Web writes into a line in base64,
    // takes a few kilobytes.
    public const int DefaultMaxLineMegabytes = 1;
    public const int DefaultMaxLineBytes = DefaultMaxLineMegabytes * 1024 * 1024;

    private const byte LineFeed = (byte)'\n';
    private const byte CarriageReturn = (byte)'\r';

    private readonly int _maxLineBytes;
    private readonly PooledReadBuffer _buffer;

    // Of the unread bytes: how many are known to hold no line end.
    private int _scanned;

    // Of a line longer than the reader holds: the unread bytes kept, the bytes passed over since, and whether
    // the last of those was a carriage return, which ends the line together with a line feed right after it.
    private bool _isCutting;
    private int _kept;
    private long _passedOver;
    private bool _passedOverEndsInCarriageReturn;

    public TextLineReader(Stream stream, int maxLineBytes = DefaultMaxLineBytes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLineBytes, 1);
        _maxLineBytes = maxLineBytes;
        _buffer = new PooledReadBuffer(stream, Math.Min(PooledReadBuffer.DefaultInitialSize, maxLineBytes + 2));
    }

    /// <summary>Of the stream, up to the end of the last line read.</summary>
    public long BytesRead { get; private set; }

    /// <summary>Of the last line read, from 1.</summary>
    public int LineNumber { get; private set; }

    public int CutLines { get; private set; }

    /// <returns>The next line, empty ones included; <see langword="null"/> once the stream ends. A stream that ends
    /// with a line end has no empty line after it.</returns>
    public async ValueTask<TextLine?> ReadAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            if (_buffer.IsStartChecked && TryTakeLine(out var line))
                return line;

            BytesRead += await _buffer.FillAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    public void Dispose() => _buffer.Dispose();

    /// <param name="line">Null once the stream ends.</param>
    /// <returns>False when more of the stream is needed.</returns>
    private bool TryTakeLine(out TextLine? line)
    {
        line = null;
        var lineFeed = _buffer.Unread[_scanned..].IndexOf(LineFeed);
        if (lineFeed >= 0)
        {
            line = TakeEndedLine(_scanned + lineFeed);
            return true;
        }

        if (_buffer.IsEnded)
            return TakeLastLine(out line);

        if (_isCutting)
            PassOver(_buffer.UnreadLength - _kept);
        else if (_buffer.UnreadLength > _maxLineBytes + 1)
            BeginCutting();
        else
            _scanned = _buffer.UnreadLength;

        return false;
    }

    /// <param name="length">Of the line from the first unread byte up to its line feed, the bytes it passes over not
    /// counted.</param>
    private TextLine TakeEndedLine(int length)
    {
        var carriageReturn = length > _kept || !_isCutting
            ? length > 0 && _buffer.Unread[length - 1] == CarriageReturn
            : _passedOverEndsInCarriageReturn;
        var end = carriageReturn ? TextLineEnd.CarriageReturnLineFeed : TextLineEnd.LineFeed;

        TextLine line;
        if (_isCutting)
        {
            line = Cut(_buffer.Unread[.._kept], end, isWhole: true);
        }
        else
        {
            var content = _buffer.Unread[..(carriageReturn ? length - 1 : length)];
            line = content.Length > _maxLineBytes ? Cut(content, end, isWhole: false) : Decode(content, end);
        }

        Consume(length + 1);
        return line;
    }

    private bool TakeLastLine(out TextLine? line)
    {
        line = null;
        var length = _buffer.UnreadLength;
        if (length == 0 && !_isCutting)
            return true;

        var content = _buffer.Unread;
        line = _isCutting || content.Length > _maxLineBytes
            ? Cut(content, TextLineEnd.EndOfStream, isWhole: _isCutting)
            : Decode(content, TextLineEnd.EndOfStream);

        Consume(length);
        return true;
    }

    // The bytes past what the reader keeps of a line are dropped as they arrive, so the buffer never grows past the
    // longest line it holds.
    private void BeginCutting()
    {
        _isCutting = true;
        _kept = CutLength(_buffer.Unread, _maxLineBytes);
        PassOver(_buffer.UnreadLength - _kept);
    }

    private void PassOver(int count)
    {
        if (count == 0)
            return;

        _passedOverEndsInCarriageReturn = _buffer.Unread[^1] == CarriageReturn;
        _passedOver += count;
        _buffer.Drop(count);
        _scanned = _kept;
    }

    /// <param name="isWhole">The bytes are just what the reader kept of the line, already no longer than it holds.</param>
    private TextLine Cut(ReadOnlySpan<byte> content, TextLineEnd end, bool isWhole)
    {
        CutLines++;
        var kept = isWhole ? content : content[..CutLength(content, _maxLineBytes)];
        return Decode(kept, end) with { IsCut = true };
    }

    // Back to where a character begins, so the cut makes no sequence of its own invalid.
    private static int CutLength(ReadOnlySpan<byte> line, int maxBytes)
    {
        var length = maxBytes;
        for (var step = 0; step < 3 && length > 0 && IsContinuationByte(line[length]); step++)
            length--;

        return length;
    }

    private static bool IsContinuationByte(byte value) => (value & 0b1100_0000) == 0b1000_0000;

    private TextLine Decode(ReadOnlySpan<byte> content, TextLineEnd end)
    {
        LineNumber++;
        return new TextLine(Encoding.UTF8.GetString(content), end, IsCut: false);
    }

    private void Consume(int count)
    {
        _buffer.Take(count);
        BytesRead += count + _passedOver;
        _scanned = 0;
        _isCutting = false;
        _kept = 0;
        _passedOver = 0;
        _passedOverEndsInCarriageReturn = false;
    }
}

/// <param name="IsCut">The line was longer than the reader holds: <see cref="Text"/> is only its start.</param>
public readonly record struct TextLine(string Text, TextLineEnd End, bool IsCut);

/// <summary>How a line ended: a format may tell the end of an entry from a line break within one by nothing else.</summary>
public enum TextLineEnd
{
    CarriageReturnLineFeed,
    LineFeed,

    /// <summary>The last line, with no line end after it.</summary>
    EndOfStream,
}
