using MultiMessengerAnalytics.ConversationProvider.FileImport.Text;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;

using System.Text;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

/// <summary>A message or a line of the service as the text writes it: its date not yet read as a time, its author not
/// yet named by an id.</summary>
/// <param name="Lead">What its first line holds before <paramref name="Body"/>: the date and the author as written.</param>
/// <param name="Author">Null for a line that names no author.</param>
/// <param name="HasCutLine">A line of it was longer than the reader holds; its text keeps the start.</param>
internal sealed record RawEntry(LineDate Date, string Lead, string? Author, string Body, bool HasCutLine);

/// <summary>A chat's text read into entries.</summary>
internal sealed class ChatText
{
    public required WhatsAppSource Source { get; init; }

    public required LineStart FirstStart { get; init; }

    public required IReadOnlyList<RawEntry> Entries { get; init; }

    /// <summary>Lines before the first date: Web's notice of encryption, its line saying the export is cut short.</summary>
    public required int PreambleLines { get; init; }

    public required bool IsCutShort { get; init; }

    /// <summary>Of WhatsApp's own words before the first date.</summary>
    public required IReadOnlyList<string> PreambleLanguages { get; init; }

    public required int CutLines { get; init; }

    public required IReadOnlySet<string> UnknownHalfDayMarkers { get; init; }
}

/// <param name="Chat">Null when the text is no chat, or one that cannot be read alone.</param>
/// <param name="Problem">Why there is no chat; null with one.</param>
internal readonly record struct ChatTextRead(ChatText? Chat, WhatsAppFormatProblem? Problem);

/// <summary>
/// Reads a chat's text into entries: a line starting with a date of the file's shape starts an entry, any other
/// line goes on the entry before it — so a line someone wrote that looks like the start of a message becomes one,
/// unless its date turns out not to exist (<see cref="DatedEntries"/>), and there is no guard of time going back, which
/// would glue together messages that came late. iPhone is the exception:
/// it ends a message with a carriage return and a line feed and breaks lines within one with a bare line feed, so a
/// line after a bare line feed always goes on. Who wrote an entry is read here, by each source's rule; what the
/// text means is left to the mapping.
/// </summary>
internal sealed class ChatLines
{
    // WhatsApp's own lines come first in a file: Web's notice of encryption and the line saying it is cut short.
    private const int MaxLinesBeforeFirstMessage = 10;

    // A profile's name holds up to 25 characters, a name from the address book more; a would-be author longer than
    // this is a line of the service with ": " inside, a group's title or a notice.
    private const int MaxAuthorLength = 60;

    private const string WebOwnLineStart = "- ";

    private const int LinesPerProgressReport = 4096;

    private readonly TextLineReader _lines;
    private readonly bool _isWebText;
    private readonly Action? _onProgress;
    private readonly List<RawEntry> _entries = [];
    private readonly Dictionary<string, string> _authors = new(StringComparer.Ordinal);
    private readonly SortedSet<string> _unknownHalfDayMarkers = new(StringComparer.Ordinal);
    private readonly StringBuilder _body = new();

    private WhatsAppSource _source;
    private LineStart? _firstStart;
    private LineStart _pendingStart;
    private string _pendingLine = string.Empty;
    private bool _hasPending;
    private bool _pendingHasCutLine;
    private int _preambleLines;
    private bool _isCutShort;
    private readonly List<string> _preambleLanguages = [];
    private bool _hasSeenCarriageReturn;
    private WhatsAppFormatProblem _problem = WhatsAppFormatProblem.NotWhatsAppExport;

    private ChatLines(TextLineReader lines, bool isWebText, Action? onProgress)
    {
        _lines = lines;
        _isWebText = isWebText;
        _onProgress = onProgress;
    }

    /// <param name="isWebText">The text is <c>chat.txt</c> of Web's archive.</param>
    /// <param name="onProgress">Called now and then while the text is read.</param>
    /// <exception cref="WhatsAppFormatException">The year of the first date is of another calendar.</exception>
    public static async Task<ChatTextRead> ReadAsync(
        TextLineReader lines, bool isWebText, Action? onProgress, CancellationToken cancellationToken)
    {
        var reader = new ChatLines(lines, isWebText, onProgress);
        return await reader.ReadAsync(cancellationToken).ConfigureAwait(false)
            ? new ChatTextRead(reader.ToText(), Problem: null)
            : new ChatTextRead(null, reader._problem);
    }

    private async Task<bool> ReadAsync(CancellationToken cancellationToken)
    {
        var previousEndedMessage = false;
        while (await _lines.ReadAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            if (!Take(line, previousEndedMessage))
                return false;

            previousEndedMessage = line.End == TextLineEnd.CarriageReturnLineFeed;
            _hasSeenCarriageReturn |= previousEndedMessage;
            if (_lines.LineNumber % LinesPerProgressReport == 0)
                _onProgress?.Invoke();
        }

        Flush();
        return _firstStart is not null;
    }

    /// <returns>False once too many lines have gone by without a date, or the text turns out to be Web's.</returns>
    private bool Take(TextLine line, bool previousEndedMessage)
    {
        var isStart = DateLines.TryRead(line.Text, out var start) && (_firstStart is not { } first || start.Shape == first.Shape);
        if (isStart && _firstStart is not null && _source == WhatsAppSource.IPhone && _hasSeenCarriageReturn && !previousEndedMessage)
            isStart = false;

        if (isStart)
        {
            if (_firstStart is null)
                Begin(start);

            if (IsWebsAlone(line.Text.AsSpan(start.RestAt)))
            {
                _problem = WhatsAppFormatProblem.WebTextWithoutArchive;
                return false;
            }

            Flush();
            if (start.Date.HalfDay == HalfDay.Unknown && start.HalfDayMarker is { } marker)
                _unknownHalfDayMarkers.Add(marker);

            _hasPending = true;
            _pendingStart = start;
            _pendingLine = line.Text;
            _pendingHasCutLine = line.IsCut;
            _body.Append(line.Text, start.RestAt, line.Text.Length - start.RestAt);
            return true;
        }

        if (_hasPending)
        {
            _body.Append('\n').Append(line.Text);
            _pendingHasCutLine |= line.IsCut;
            return true;
        }

        _preambleLines++;
        _isCutShort |= WhatsAppLanguages.IsCutShort(line.Text.Trim());
        _preambleLanguages.AddRange(WhatsAppLanguages.LanguagesOf(line.Text.Trim()));
        if (DateLines.StartsWithTimeBeforeDate(line.Text))
            _problem = WhatsAppFormatProblem.TimeBeforeDate;

        return _preambleLines <= MaxLinesBeforeFirstMessage;
    }

    private void Begin(LineStart start)
    {
        if (start.IsOtherCalendar)
            throw new WhatsAppFormatException(WhatsAppFormatProblem.OtherCalendar);

        _firstStart = start;
        _source = !start.Shape.IsBracketed ? WhatsAppSource.Android
            : _isWebText ? WhatsAppSource.Web
            : WhatsAppSource.IPhone;
    }

    // Web's text looks like iPhone's but for its own lines: a dash after the date, and the notice of encryption before
    // any date. A file with iPhone's ends of lines is iPhone's, whatever text someone pasted into it.
    private bool IsWebsAlone(ReadOnlySpan<char> rest) =>
        _source == WhatsAppSource.IPhone && !_hasSeenCarriageReturn
        && (_preambleLanguages.Count > 0 || rest.StartsWith(WebOwnLineStart, StringComparison.Ordinal));

    private void Flush()
    {
        if (!_hasPending)
            return;

        var rest = _body.ToString();
        var (author, body) = Split(rest);
        var lead = _pendingLine[..(_pendingStart.RestAt + rest.Length - body.Length)];
        _entries.Add(new RawEntry(_pendingStart.Date, lead, author is null ? null : Pooled(author), body, _pendingHasCutLine));
        _body.Clear();
        _hasPending = false;
    }

    // Web marks its own lines with "- " after the date, Android and old iPhone files by naming no author.
    private (string? Author, string Body) Split(string rest)
    {
        switch (_source)
        {
            case WhatsAppSource.Web when rest.StartsWith(WebOwnLineStart, StringComparison.Ordinal):
                return (null, rest[WebOwnLineStart.Length..]);
            case WhatsAppSource.Web:
                return AuthorOf(rest) is { } split ? split : (null, rest);
            case WhatsAppSource.IPhone:
                return (AuthorOf(rest) ?? AlbumLineOf(rest)) is { } iPhoneSplit ? iPhoneSplit : (null, rest);
            default:
                return AndroidAuthorOf(rest);
        }
    }

    // On Android a line of the service names no author, so one with ": " inside looks like a message: what keeps it
    // a line of the service is the lists of such lines and the length of a name.
    private static (string? Author, string Body) AndroidAuthorOf(string rest)
    {
        if (WhatsAppLanguages.IsServiceLine(DateLines.WithoutDirectionMarks(FirstLineOf(rest))))
            return (null, rest);

        if (AuthorOf(rest) is { } split)
            return LengthOf(split.Author) <= MaxAuthorLength ? split : (null, rest);

        return AlbumLineOf(rest) is { } albumLine ? albumLine : (null, rest);
    }

    // The line before an album's photos: the author and nothing after, not even a space.
    private static (string Author, string Body)? AlbumLineOf(string rest) =>
        rest.EndsWith(':') && !rest.Contains(": ", StringComparison.Ordinal) && !rest.Contains('\n', StringComparison.Ordinal)
        && LengthOf(rest) - 1 <= MaxAuthorLength
            ? (rest[..^1], string.Empty)
            : null;

    // The first ": " parts the author from the text, so a name with ": " in it loses its end to the text.
    private static (string Author, string Body)? AuthorOf(string rest)
    {
        var colon = rest.IndexOf(": ", StringComparison.Ordinal);
        if (colon < 0 || rest.AsSpan(0, colon).Contains('\n'))
            return null;

        return (rest[..colon], rest[(colon + 2)..]);
    }

    private static string FirstLineOf(string text) => text.IndexOf('\n', StringComparison.Ordinal) is var end and >= 0 ? text[..end] : text;

    private static int LengthOf(string text) => text.EnumerateRunes().Count();

    // A chat's few authors are written once for each of its messages.
    private string Pooled(string author)
    {
        if (_authors.TryGetValue(author, out var pooled))
            return pooled;

        _authors.Add(author, author);
        return author;
    }

    private ChatText ToText() => new()
    {
        Source = _source,
        FirstStart = _firstStart ?? throw new InvalidOperationException("The text has no entry."),
        Entries = _entries,
        PreambleLines = _preambleLines,
        IsCutShort = _isCutShort,
        PreambleLanguages = _preambleLanguages,
        CutLines = _lines.CutLines,
        UnknownHalfDayMarkers = _unknownHalfDayMarkers,
    };
}
