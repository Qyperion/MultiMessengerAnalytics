using System.Globalization;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Json;

/// <summary>Reads a file of JSON Lines front to back, one line at a time, holding no more of the file than the line it
/// reads. A byte order mark at the start and lines with nothing but white space are passed over; a line may end in
/// <c>\r\n</c>.</summary>
public sealed class JsonLinesReader : IDisposable
{
    public const int DefaultMaxLineBytes = 16 * 1024 * 1024;

    private readonly int _maxLineBytes;
    private readonly PooledReadBuffer _buffer;

    // Of the unread bytes: how many are known to hold no line end.
    private int _scanned;
    private bool _isPassingLongLine;

    public JsonLinesReader(Stream stream, int maxLineBytes = DefaultMaxLineBytes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLineBytes, 1);
        _maxLineBytes = maxLineBytes;
        _buffer = new PooledReadBuffer(stream, Math.Min(PooledReadBuffer.DefaultInitialSize, maxLineBytes + 1));
    }

    /// <summary>Of the stream, up to the end of the last line read.</summary>
    public long BytesRead { get; private set; }

    /// <summary>Of the last line read, from 1, counting the lines passed over.</summary>
    public int LineNumber { get; private set; }

    /// <returns>The next line that is not blank, parsed over the reader's own buffer: it must be disposed before the
    /// next read. <see langword="null"/> once the stream ends.</returns>
    /// <exception cref="JsonLinesException">The line is not one JSON value, is longer than the reader holds, or is the
    /// last one and breaks off. Reading may go on after it: the line is passed over.</exception>
    public async ValueTask<JsonDocument?> ReadAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            if (_buffer.IsStartChecked && TryTakeLine(out var line, out var isLast))
            {
                if (line is not { } content)
                    return null;

                if (!IsBlank(content.Span))
                    return Parse(content, isLast);
            }
            else
            {
                BytesRead += await _buffer.FillAsync(cancellationToken).ConfigureAwait(false);
            }
        }
    }

    public void Dispose() => _buffer.Dispose();

    /// <param name="line">The line without its end; null once the stream ends.</param>
    /// <returns>False when more of the stream is needed.</returns>
    private bool TryTakeLine(out ReadOnlyMemory<byte>? line, out bool isLast)
    {
        line = null;
        isLast = false;
        var lineEnd = _buffer.Unread[_scanned..].IndexOf((byte)'\n');
        if (lineEnd >= 0)
        {
            var length = _scanned + lineEnd;
            _scanned = 0;
            var content = _buffer.UnreadMemory[..length];
            Consume(length + 1);
            if (_isPassingLongLine)
            {
                _isPassingLongLine = false;
                line = ReadOnlyMemory<byte>.Empty;
                return true;
            }

            LineNumber++;
            if (length > _maxLineBytes)
                throw new JsonLinesException(JsonLinesProblem.TooLong, LineNumber);

            line = content;
            return true;
        }

        _scanned = _buffer.UnreadLength;
        if (_buffer.IsEnded)
            return TakeLastLine(out line, out isLast);

        if (_scanned > _maxLineBytes || _isPassingLongLine)
            PassLongLine();

        return false;
    }

    private bool TakeLastLine(out ReadOnlyMemory<byte>? line, out bool isLast)
    {
        isLast = true;
        line = null;
        if (_scanned == 0)
            return true;

        var content = _buffer.UnreadMemory[.._scanned];
        Consume(_scanned);
        _scanned = 0;
        if (_isPassingLongLine)
        {
            _isPassingLongLine = false;
            return true;
        }

        LineNumber++;
        if (content.Length > _maxLineBytes)
            throw new JsonLinesException(JsonLinesProblem.TooLong, LineNumber);

        line = content;
        return true;
    }

    // The line is dropped as it arrives, up to its end, so the buffer never grows past the longest line it holds.
    private void PassLongLine()
    {
        Consume(_scanned);
        _scanned = 0;
        if (_isPassingLongLine)
            return;

        _isPassingLongLine = true;
        LineNumber++;
        throw new JsonLinesException(JsonLinesProblem.TooLong, LineNumber);
    }

    private JsonDocument Parse(ReadOnlyMemory<byte> line, bool isLast)
    {
        try
        {
            return JsonDocument.Parse(line);
        }
        catch (JsonException exception)
        {
            throw new JsonLinesException(isLast ? JsonLinesProblem.BrokenOff : JsonLinesProblem.NotJson, LineNumber, exception);
        }
    }

    private void Consume(int count)
    {
        _buffer.Take(count);
        BytesRead += count;
    }

    private static bool IsBlank(ReadOnlySpan<byte> line) => line.IndexOfAnyExcept((byte)' ', (byte)'\t', (byte)'\r') < 0;
}

public enum JsonLinesProblem
{
    /// <summary>A whole line that is not one JSON value.</summary>
    NotJson,

    /// <summary>A line longer than the reader holds.</summary>
    TooLong,

    /// <summary>The last line, with no line end, is not a whole JSON value: the file breaks off.</summary>
    BrokenOff,
}

public sealed class JsonLinesException(JsonLinesProblem problem, int lineNumber, Exception? innerException = null)
    : Exception(DescriptionOf(problem, lineNumber), innerException)
{
    public JsonLinesProblem Problem { get; } = problem;

    public int LineNumber { get; } = lineNumber;

    private static string DescriptionOf(JsonLinesProblem problem, int lineNumber)
    {
        var description = problem switch
        {
            JsonLinesProblem.NotJson => "is not a JSON value",
            JsonLinesProblem.TooLong => "is too long to read",
            JsonLinesProblem.BrokenOff => "breaks off",
            _ => "cannot be read",
        };

        return string.Create(CultureInfo.InvariantCulture, $"Line {lineNumber} {description}.");
    }
}
