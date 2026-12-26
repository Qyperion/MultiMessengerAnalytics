using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;

/// <summary>
/// What an entry's text is: a message, the markers WhatsApp writes in place of media, a deleted message, a call,
/// a line of the service. Marks of direction WhatsApp puts around its own words and names are taken out of the text;
/// links, hashtags and mentions stay in it as written, for the analysis reads them from the text.
/// </summary>
internal static partial class WhatsAppTokens
{
    private const char LeftToRightMark = '\u200E';

    // Android writes a photo meant to be seen once as the word of a null reference, in every language.
    private const string ViewOnceOnAndroid = "null";

    private const string DocumentNameEnd = " • ";

    private const string WebPollOptionStart = "\n    - ";

    /// <summary>Reads every entry; an entry with no text after its author is an album's wrapper when the photos of its
    /// author follow within its minute, else media that never arrived — on iPhone, which marks such media, a line of the
    /// service. Whom a group's event names is told last, by the authors of the whole chat.</summary>
    public static List<WhatsAppEntry> ReadAll(
        IReadOnlyList<RawEntry> entries, IReadOnlyList<DateTime> times, WhatsAppSource source, WhatsAppDiagnostics diagnostics)
    {
        var read = new List<WhatsAppEntry>(entries.Count);
        for (var at = 0; at < entries.Count; at++)
            read.Add(Read(entries[at], times[at], source, diagnostics));

        var authors = read.Where(entry => entry.Kind != WhatsAppEntryKind.Service).Select(entry => entry.Author).OfType<string>()
            .Distinct(StringComparer.Ordinal).Select(WhatsAppNames.Normalized).ToHashSet(StringComparer.Ordinal);
        for (var at = 0; at < entries.Count; at++)
        {
            if (entries[at] is { Author: not null, Body.Length: 0 } && IsAlbumWrapper(read[at], at + 1 < read.Count ? read[at + 1] : null))
                read[at] = read[at] with { Kind = WhatsAppEntryKind.AlbumWrapper, Media = WhatsAppMedia.None };
            else if (read[at].Service == WhatsAppServiceKind.GroupEvent)
                read[at] = read[at] with { Membership = WhatsAppLanguages.MembershipOf(FirstLineOf(DateLines.WithoutDirectionMarks(entries[at].Body)), authors) };
        }

        return read;
    }

    private static WhatsAppEntry Read(RawEntry entry, DateTime time, WhatsAppSource source, WhatsAppDiagnostics diagnostics)
    {
        var text = DateLines.WithoutDirectionMarks(entry.Body);
        diagnostics.NoteLanguages(WhatsAppLanguages.LanguagesOf(text));
        var firstLine = FirstLineOf(text);
        if (entry.Author is null)
            return LineOfService(time, author: null, firstLine, source);

        var message = new WhatsAppEntry(time, WhatsAppEntryKind.Message, entry.Author);
        var isMarkedAsOwnWords = entry.Body.Length > 0 && entry.Body[0] == LeftToRightMark;
        if (MayBeCall(source, isMarkedAsOwnWords) && WhatsAppLanguages.CallOf(firstLine, withOutcome: isMarkedAsOwnWords) is { } call)
            return message with { Kind = WhatsAppEntryKind.Call, Call = call };

        // iPhone writes media that never came as a marker, so its author with nothing after is no message.
        if (entry.Body.Length == 0)
        {
            return source == WhatsAppSource.IPhone
                ? LineOfService(time, entry.Author, firstLine, source)
                : message with { Media = WhatsAppMedia.Other };
        }

        if (WebAlbumWrapper().IsMatch(text))
            return message with { Kind = WhatsAppEntryKind.AlbumWrapper };

        if (WhatsAppLanguages.IsDeleted(text))
            return message with { Kind = WhatsAppEntryKind.Unsent };

        if (WhatsAppLanguages.IsDeletedByAdmin(text))
            return message with { Kind = WhatsAppEntryKind.DeletedByAdmin };

        if (WhatsAppLanguages.WithoutEditedMarker(text) is { } unedited)
        {
            text = unedited;
            message = message with { IsEdited = true };
        }

        if (source == WhatsAppSource.Web && WhatsAppLanguages.WithoutForwardedMarker(text) is { } unforwarded)
        {
            text = unforwarded;
            message = message with { IsForwarded = true };
        }

        if (MediaOf(text, source, entry) is { } media)
            return media(message);

        if (source == WhatsAppSource.IPhone && IsLineOfMedia(entry) && entry.Body.Contains(LeftToRightMark, StringComparison.Ordinal))
            return MediaInUnknownWords(message, entry.Body, diagnostics);

        if (source == WhatsAppSource.IPhone && isMarkedAsOwnWords && !WhatsAppLanguages.IsInvitation(text))
            return LineOfService(time, entry.Author, firstLine, source);

        if (BracketedText().IsMatch(text))
            diagnostics.NoteBracketedText(text);

        return message with { Text = text };
    }

    // Web writes a call as a line of the service; iPhone marks its words as its own, a call's too, so a call's words
    // without the mark are a person's.
    private static bool MayBeCall(WhatsAppSource source, bool isMarkedAsOwnWords) => source switch
    {
        WhatsAppSource.Android => true,
        WhatsAppSource.IPhone => isMarkedAsOwnWords,
        _ => false,
    };

    private static WhatsAppEntry LineOfService(DateTime time, string? author, string line, WhatsAppSource source)
    {
        if (source == WhatsAppSource.Web && WhatsAppLanguages.IsWebCall(line))
            return new WhatsAppEntry(time, WhatsAppEntryKind.Call, author) { Call = new WhatsAppCall(WhatsAppCallKind.Unknown, IsMissed: false, Outcome: null) };

        return new WhatsAppEntry(time, WhatsAppEntryKind.Service, author) { Service = WhatsAppLanguages.ServiceKindOf(line) };
    }

    private static bool IsAlbumWrapper(WhatsAppEntry wrapper, WhatsAppEntry? next) =>
        next is { Kind: WhatsAppEntryKind.Message, Media: not WhatsAppMedia.None }
        && string.Equals(next.Author, wrapper.Author, StringComparison.Ordinal)
        && next.Time.Date == wrapper.Time.Date && next.Time.Hour == wrapper.Time.Hour && next.Time.Minute == wrapper.Time.Minute;

    // The kinds of media, each in the shapes its sources write it; null when the text is no media.
    private static Func<WhatsAppEntry, WhatsAppEntry>? MediaOf(string text, WhatsAppSource source, RawEntry entry)
    {
        var words = WhatsAppLanguages.Of(source);
        var firstLine = FirstLineOf(text);
        if (WhatsAppLanguages.IsMediaOmitted(text) || WhatsAppLanguages.IsOfOtherKind(text))
            return message => message with { Media = WhatsAppMedia.Other };

        if (WhatsAppLanguages.IsWaiting(text) || WhatsAppLanguages.IsNotExported(text)
            || (source == WhatsAppSource.Android && text == ViewOnceOnAndroid) || WhatsAppLanguages.IsViewOnce(firstLine))
            return message => message with { Media = WhatsAppMedia.Other };

        if (PollQuestionOf(text, firstLine, source, words) is { } question)
            return message => message with { Media = WhatsAppMedia.Poll, Text = TextOrNull(question) };

        if (IsContact(firstLine, words) || IsContactsShared(text, words))
            return message => message with { Media = WhatsAppMedia.Contact };

        if (IsLocation(firstLine, source, words, entry.HasCutLine) || WhatsAppLanguages.IsLiveLocation(text))
            return message => message with { Media = WhatsAppMedia.Location };

        return source switch
        {
            WhatsAppSource.Android => AndroidAttachmentOf(text, firstLine, words),
            WhatsAppSource.Web => WebOmittedOf(text, words) ?? WebAttachmentOf(text, firstLine, words),
            _ => IPhoneMediaOf(text, firstLine, words, entry),
        };
    }

    // Someone may write the word for a poll themself; a poll has its options.
    private static string? PollQuestionOf(string text, string firstLine, WhatsAppSource source, WhatsAppLanguages.SourceMarkers words)
    {
        if (source == WhatsAppSource.Web)
        {
            return LabelOf(firstLine) is { } label && words.PollWords.Contains(label) && text.Contains(WebPollOptionStart, StringComparison.Ordinal) ? firstLine[(label.Length + 2)..]
                : WebPoll().Match(text) is { Success: true } poll ? poll.Groups["question"].Value
                : null;
        }

        return PhonePoll().IsMatch(text) || (words.PollWords.Contains(firstLine) && PhonePollOption().IsMatch(text)) ? text.Split('\n')[1] : null;
    }

    private static bool IsContact(string firstLine, WhatsAppLanguages.SourceMarkers words) =>
        firstLine.EndsWith(": BEGIN:VCARD", StringComparison.Ordinal)
        && LabelOf(firstLine) is { } label && (words.ContactLabels.Contains(label) || !label.Contains(' ', StringComparison.Ordinal));

    private static bool IsContactsShared(string text, WhatsAppLanguages.SourceMarkers words) =>
        WhatsAppLanguages.IsNumberThen(text, words.ContactsSharedWords);

    // Web puts the map's picture in base64 before the place, or the place alone when it has no picture; a line too
    // long to hold keeps only the picture's start.
    private static bool IsLocation(string firstLine, WhatsAppSource source, WhatsAppLanguages.SourceMarkers words, bool hasCutLine)
    {
        if (source == WhatsAppSource.Web)
        {
            return WebLocation().IsMatch(firstLine)
                || (LabelOf(firstLine) is { } placeLabel && words.LocationLabels.Contains(placeLabel)
                    && WebPlace().IsMatch(firstLine.AsSpan(placeLabel.Length + 2)))
                || (hasCutLine && Base64Run().IsMatch(firstLine));
        }

        return LabelOf(firstLine) is { } label && firstLine.AsSpan(label.Length + 2).StartsWith("http", StringComparison.Ordinal)
            && (words.LocationLabels.Contains(label) || PhoneLocation().IsMatch(firstLine));
    }

    private static Func<WhatsAppEntry, WhatsAppEntry>? AndroidAttachmentOf(string text, string firstLine, WhatsAppLanguages.SourceMarkers words)
    {
        var attached = AndroidAttachedFile().Match(firstLine);
        if (!attached.Success || !words.FileAttachedWords.Contains(attached.Groups["words"].Value))
            return null;

        var fileName = attached.Groups["name"].Value;
        if (!MayNameFile(fileName))
            return null;

        var caption = text.Length > firstLine.Length ? text[(firstLine.Length + 1)..] : null;
        return message => message with { Media = MediaOfFileName(fileName), FileName = fileName, Text = TextOrNull(caption) };
    }

    private static Func<WhatsAppEntry, WhatsAppEntry>? WebOmittedOf(string text, WhatsAppLanguages.SourceMarkers words)
    {
        var omitted = WebOmitted().Match(text);
        if (!omitted.Success || !words.Omitted.TryGetValue(omitted.Groups["marker"].Value, out var media))
            return null;

        var caption = omitted.Groups["caption"].Value;
        return message => message with { Media = media, Text = TextOrNull(caption) };
    }

    // An export with media writes "name (file attached) caption", for a file without a name the word for its kind, and
    // "GIF attached caption".
    private static Func<WhatsAppEntry, WhatsAppEntry>? WebAttachmentOf(string text, string firstLine, WhatsAppLanguages.SourceMarkers words)
    {
        foreach (var gif in words.GifAttachedWords)
        {
            if (text == gif || text.StartsWith(gif + " ", StringComparison.Ordinal))
                return message => message with { Media = WhatsAppMedia.Gif, Text = TextOrNull(text[gif.Length..].TrimStart(' ')) };
        }

        foreach (var attached in words.FileAttachedWords)
        {
            var marker = $" ({attached})";
            var nameEnd = firstLine.IndexOf(marker, StringComparison.Ordinal);
            var captionStart = nameEnd + marker.Length;
            if (nameEnd <= 0 || (captionStart < text.Length && text[captionStart] is not (' ' or '\n')))
                continue;

            var name = firstLine[..nameEnd];
            if (!MayNameFile(name) && !words.MediaNames.ContainsKey(name))
                continue;

            var fileName = Path.HasExtension(name) ? name : null;
            var media = fileName is not null ? MediaOfFileName(fileName) : words.MediaNames.GetValueOrDefault(name, WhatsAppMedia.Other);
            var caption = captionStart < text.Length ? text[(captionStart + 1)..] : null;
            return message => message with { Media = media, FileName = fileName, Text = TextOrNull(caption) };
        }

        return null;
    }

    // "Here is my CV (file attached)" is what someone typed: a file's name of several words ends in an extension.
    private static bool MayNameFile(string name) =>
        !name.Contains(' ', StringComparison.Ordinal)
        || (Path.GetExtension(name) is { Length: > 1 } extension && !extension.Contains(' ', StringComparison.Ordinal));

    // iPhone puts a mark of direction before the date of a message with media, and of no other line, in every language.
    private static bool IsLineOfMedia(RawEntry entry) => entry.Lead.StartsWith(LeftToRightMark);

    // WhatsApp's words, here of a language no list knows, start with a mark of direction: what stands before them is the
    // caption or a document's name.
    private static WhatsAppEntry MediaInUnknownWords(WhatsAppEntry message, string body, WhatsAppDiagnostics diagnostics)
    {
        diagnostics.NoteUnknownMarker(body[(body.LastIndexOf(LeftToRightMark) + 1)..]);

        var before = DateLines.WithoutDirectionMarks(body[..body.IndexOf(LeftToRightMark, StringComparison.Ordinal)]);
        return before.EndsWith(DocumentNameEnd, StringComparison.Ordinal)
            ? message with { Media = WhatsAppMedia.File, FileName = before[..^DocumentNameEnd.Length] }
            : message with { Media = WhatsAppMedia.Other, Text = TextOrNull(before.TrimEnd()) };
    }

    private static Func<WhatsAppEntry, WhatsAppEntry>? IPhoneMediaOf(string text, string firstLine, WhatsAppLanguages.SourceMarkers words, RawEntry entry)
    {
        var attached = IPhoneAttachedFile().Match(text);
        if (attached.Success && (IsLineOfMedia(entry) || words.FileAttachedWords.Contains(attached.Groups["word"].Value)))
        {
            var fileName = attached.Groups["name"].Value;
            var before = text[..attached.Index].Trim();

            // Before a document stands its name, which the archive's file has after a number; before other media, the caption.
            var caption = fileName.EndsWith("-" + DocumentNameOf(before), StringComparison.Ordinal) ? null : before;
            return message => message with { Media = MediaOfFileName(fileName), FileName = fileName, Text = TextOrNull(caption) };
        }

        if (words.Omitted.TryGetValue(text, out var media))
            return message => message with { Media = media };

        foreach (var end in words.DocumentOmittedEnds)
        {
            if (!firstLine.EndsWith(end, StringComparison.Ordinal) || !entry.Body.Contains(LeftToRightMark + end, StringComparison.Ordinal))
                continue;

            var fileName = DocumentNameOf(firstLine[..^end.Length].TrimEnd());
            return message => message with { Media = WhatsAppMedia.File, FileName = TextOrNull(fileName) };
        }

        return CaptionedOmittedOf(text, words, entry.Body);
    }

    // "Resume.pdf • 2 pages": the length follows the name of a document that has pages.
    private static string DocumentNameOf(string text) =>
        text.IndexOf(DocumentNameEnd, StringComparison.Ordinal) is var end and > 0 ? text[..end] : text;

    // A caption stands before the marker in its line: "At the lake ⟨LRM⟩image omitted". The mark of direction WhatsApp
    // puts before its own words tells the marker from the same words someone wrote at a text's end.
    private static Func<WhatsAppEntry, WhatsAppEntry>? CaptionedOmittedOf(string text, WhatsAppLanguages.SourceMarkers words, string body)
    {
        foreach (var (marker, media) in words.Omitted)
        {
            var captionEnd = text.Length - marker.Length - 1;
            if (captionEnd > 0 && text[captionEnd] == ' ' && text.EndsWith(marker, StringComparison.Ordinal)
                && body.Contains(LeftToRightMark + marker, StringComparison.Ordinal))
            {
                var caption = text[..captionEnd];
                return message => message with { Media = media, Text = TextOrNull(caption) };
            }
        }

        return null;
    }

    /// <summary>Android names a file by its kind (<c>IMG-</c>, <c>VID-</c>…), iPhone by a word after its number
    /// (<c>00000035-PHOTO-…</c>), the same for a voice message, which is <c>.opus</c>, and an audio file; a GIF and a
    /// video message arrive on Android as video.</summary>
    private static WhatsAppMedia MediaOfFileName(string fileName)
    {
        if (fileName.EndsWith(".vcf", StringComparison.OrdinalIgnoreCase))
            return WhatsAppMedia.Contact;

        foreach (var (prefix, media) in AndroidFilePrefixes)
        {
            if (fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return media;
        }

        foreach (var (word, media) in IPhoneFileWords)
        {
            if (fileName.Contains(word, StringComparison.OrdinalIgnoreCase))
                return media == WhatsAppMedia.Audio && fileName.EndsWith(".opus", StringComparison.OrdinalIgnoreCase) ? WhatsAppMedia.Voice : media;
        }

        return WhatsAppMedia.File;
    }

    private static readonly (string Prefix, WhatsAppMedia Media)[] AndroidFilePrefixes =
    [
        ("IMG-", WhatsAppMedia.Photo), ("VID-", WhatsAppMedia.Video), ("PTT-", WhatsAppMedia.Voice), ("AUD-", WhatsAppMedia.Audio),
        ("STK-", WhatsAppMedia.Sticker),
    ];

    private static readonly (string Word, WhatsAppMedia Media)[] IPhoneFileWords =
    [
        ("-PHOTO-", WhatsAppMedia.Photo), ("-VIDEO-", WhatsAppMedia.Video), ("-AUDIO-", WhatsAppMedia.Audio),
        ("-STICKER-", WhatsAppMedia.Sticker), ("-GIF-", WhatsAppMedia.Gif),
    ];

    /// <summary>What stands before the first ": " of a line, when it is short enough to be a word.</summary>
    private static string? LabelOf(string line)
    {
        var colon = line.IndexOf(": ", StringComparison.Ordinal);
        return colon is > 0 and <= 40 ? line[..colon] : null;
    }

    private static string? TextOrNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;

    private static string FirstLineOf(string text) => text.IndexOf('\n', StringComparison.Ordinal) is var end and >= 0 ? text[..end] : text;

    // Web names a message's kind as WhatsApp keeps it, untranslated: "<album message>", "<Повідомлення (album)>".
    [GeneratedRegex(@"^<(?:[^<>\n]*[ (])?album(?:[ )][^<>\n]*)?>$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WebAlbumWrapper();

    [GeneratedRegex(@"^<[^<>\n]+>$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex BracketedText();

    [GeneratedRegex(@"^(?<marker><[^<>\n]+>)(?: (?<caption>[\s\S]*))?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WebOmitted();

    [GeneratedRegex(@"^(?<name>.+?) \((?<words>[^()]+)\)$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AndroidAttachedFile();

    [GeneratedRegex(@"<(?<word>[^<>:\s]+): (?<name>[^<>\n]+)>$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex IPhoneAttachedFile();

    // A poll of a language no list knows: one word with a colon, the question, then options with their votes.
    [GeneratedRegex(@"^\p{Lu}+:\n[^\n]+(?:\n\p{Lu}+: [^\n]+ \([0-9]+ [^\n()]+\)){2,}\n?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PhonePoll();

    // In a language whose word for a poll is known one option tells it, and the question may take several lines.
    [GeneratedRegex(@"\n\p{Lu}+: [^\n]+ \([0-9]+ [^\n()]+\)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PhonePollOption();

    [GeneratedRegex(@"^[^:\n]{1,40}: (?<question>[^\n]+)(?:\n {4}- [^\n]*){2,}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WebPoll();

    [GeneratedRegex(@"^\p{L}[\p{L} ]{0,30}: https://maps\.google\.com/\?q=", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PhoneLocation();

    [GeneratedRegex(@"^[A-Za-z0-9+/]{64,}={0,2}: .+ - https?://\S+$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WebLocation();

    [GeneratedRegex(@"^.+ - https?://\S+$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WebPlace();

    [GeneratedRegex(@"^[A-Za-z0-9+/]{64,}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Base64Run();
}
