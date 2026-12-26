using System.Globalization;
using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

/// <summary>What stays the same in the date of every line a file starts a message with; a line whose date is shaped
/// otherwise is text of a message, however much it looks like a date.</summary>
internal readonly record struct DateShape(
    bool IsBracketed, char DateSeparator, bool HasComma, char TimeSeparator, bool HasSeconds, bool HasHalfDay, bool IsYearFirst);

/// <summary>A date and time as a line writes them, before the file tells which of the first two numbers is the day.</summary>
/// <param name="Hour">As written: on a twelve-hour clock, still to be turned by <see cref="HalfDay"/>.</param>
internal readonly record struct LineDate(int First, int Second, int Third, int Hour, int Minute, int Seconds, HalfDay HalfDay);

/// <param name="RestAt">Where the line goes on after the date: after "] " in brackets, after " - " without.</param>
/// <param name="HalfDayMarker">As written, when there is one.</param>
/// <param name="IsOtherCalendar">The year carries an era's letters, as a phone set to the Buddhist or the Japanese
/// calendar writes it.</param>
internal readonly record struct LineStart(
    LineDate Date, DateShape Shape, int RestAt, string? HalfDayMarker, bool IsOtherCalendar);

/// <summary>
/// Reads the date a line starts with. The phone's region decides how a date looks — the order of its parts, its
/// separators, a twelve- or twenty-four-hour clock, seconds or none — so nothing of it is known beforehand: each line is
/// read for the parts any of the looks has, and the file's first line fixes the shape the rest must keep. Marks of
/// direction are passed over and digits of other scripts read as their values.
/// </summary>
internal static partial class DateLines
{
    // The date and the time take some thirty characters; marks of direction around Arabic digits add a few.
    private const int HeadLength = 80;

    public static bool TryRead(string line, out LineStart start)
    {
        start = default;
        if (!MayStartWithDate(line))
            return false;

        Span<int> positions = stackalloc int[HeadLength];
        var head = HeadOf(line, positions);
        var match = LineStartPattern().Match(head);
        if (!match.Success || match.Groups["open"].Success != match.Groups["close"].Success)
            return false;

        var first = match.Groups["first"].ValueSpan;
        var third = match.Groups["third"].ValueSpan;
        var pre = match.Groups["pre"];
        var post = match.Groups["post"];
        var isOtherCalendar = match.Groups["era"].Success || match.Groups["eraYear"].Success;

        // A word before the time is a marker of the half of the day when it is one or when nothing parts it from the
        // hour ("上午10:50"); a word with a space after it is a word between the date and the time ("klo 21.25").
        var marker = post.Success ? post.Value.Trim()
            : pre.Success && (HalfDayMarkers.IsKnown(pre.Value) || !match.Groups["preSpace"].Success) ? pre.Value
            : null;
        var halfDay = marker is null ? HalfDay.None : HalfDayMarkers.Of(marker);

        var shape = new DateShape(
            IsBracketed: match.Groups["open"].Success,
            DateSeparator: match.Groups["dateSeparator"].ValueSpan[0],
            HasComma: match.Groups["comma"].Success,
            TimeSeparator: match.Groups["timeSeparator"].ValueSpan[0],
            HasSeconds: match.Groups["seconds"].Success,
            HasHalfDay: marker is not null,
            IsYearFirst: first.Length == 4);
        var date = new LineDate(
            NumberOf(first),
            NumberOf(match.Groups["second"].ValueSpan),
            isOtherCalendar && !match.Groups["third"].Success ? 0 : NumberOf(third),
            NumberOf(match.Groups["hour"].ValueSpan),
            NumberOf(match.Groups["minute"].ValueSpan),
            match.Groups["seconds"].Success ? NumberOf(match.Groups["seconds"].ValueSpan) : 0,
            halfDay);

        var lastMatched = match.Index + match.Length - 1;
        start = new LineStart(
            date,
            shape,
            RestAt: Math.Min(positions[lastMatched] + 1, line.Length),
            HalfDayMarker: marker,
            IsOtherCalendar: isOtherCalendar);
        return true;
    }

    /// <summary>The line starts with a time and then a date, an order <see cref="TryRead"/> does not read.</summary>
    public static bool StartsWithTimeBeforeDate(string line)
    {
        if (!MayStartWithDate(line))
            return false;

        Span<int> positions = stackalloc int[HeadLength];
        var match = TimeBeforeDatePattern().Match(HeadOf(line, positions));
        return match.Success && match.Groups["open"].Success == match.Groups["close"].Success;
    }

    // Most lines that go on a message start with a letter: they are passed over before anything is built.
    private static bool MayStartWithDate(string line)
    {
        foreach (var character in line)
        {
            if (IsDirectionMark(character))
                continue;

            return character == '[' || char.IsDigit(character);
        }

        return false;
    }

    private static string HeadOf(string line, Span<int> positions)
    {
        Span<char> head = stackalloc char[HeadLength];
        var length = 0;
        for (var at = 0; at < line.Length && length < HeadLength; at++)
        {
            var character = line[at];
            if (IsDirectionMark(character))
                continue;

            positions[length] = at;
            head[length++] = character switch
            {
                _ when char.IsDigit(character) => (char)('0' + NumberOf([character])),
                ArabicComma => ',',
                _ => character,
            };
        }

        return new string(head[..length]);
    }

    private const char ArabicComma = '\u060C';

    public static bool IsDirectionMark(char character) => character is '\u200E' or '\u200F' or '\u061C'
        or (>= '\u202A' and <= '\u202E') or (>= '\u2066' and <= '\u2069');

    public static string WithoutDirectionMarks(string text) =>
        text.Any(IsDirectionMark) ? string.Concat(text.Where(character => !IsDirectionMark(character))) : text;

    /// <param name="digits">Of any script, read by their values.</param>
    public static int NumberOf(ReadOnlySpan<char> digits)
    {
        var number = 0;
        foreach (var digit in digits)
            number = (number * 10) + CharUnicodeInfo.GetDecimalDigitValue(digit);

        return number;
    }

    [GeneratedRegex(
        """
        ^(?<open>\[)?
        (?<first>[0-9]{1,4})(?<dateSeparator>[./-])[\x20\u00A0]?(?<second>[0-9]{1,2})\k<dateSeparator>[\x20\u00A0]?(?:(?<third>[0-9]{1,4})\.?|(?<eraYear>[A-Z][0-9]{1,2}))
        (?<era>[\x20\u00A0][A-Z]{2,3}\.?)?
        (?<comma>,)?
        [\x20\u00A0\u202F]
        (?:(?<pre>\p{L}[\p{L}.]{0,7})(?<preSpace>[\x20\u00A0\u202F])?)?
        (?<hour>[0-9]{1,2})(?<timeSeparator>[:.])(?<minute>[0-9]{2})(?:\k<timeSeparator>(?<seconds>[0-9]{2}))?
        (?:[\x20\u00A0\u202F]?(?<post>[^\]\s0-9\-][^\]\n]{0,11}?))?
        (?:(?<close>\])(?:\x20|$)|\x20-\x20)
        """,
        RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex LineStartPattern();

    [GeneratedRegex(
        """
        ^(?<open>\[)?
        [0-9]{1,2}(?<timeSeparator>[:.])[0-9]{2}(?:\k<timeSeparator>[0-9]{2})?
        (?:[\x20\u00A0\u202F]?\p{L}[\p{L}.]{0,7})?
        ,?[\x20\u00A0\u202F]
        [0-9]{1,4}(?<dateSeparator>[./-])[0-9]{1,2}\k<dateSeparator>[0-9]{1,4}
        (?:(?<close>\])(?:\x20|$)|\x20-\x20)
        """,
        RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex TimeBeforeDatePattern();
}
