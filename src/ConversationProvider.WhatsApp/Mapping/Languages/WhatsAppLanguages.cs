using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;

using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping.Languages;

/// <summary>
/// The languages the reader knows and what their words come to. A file's language is never settled beforehand: a line
/// is held against the words of every language. Whole texts and lines of the service are held against every source's
/// words too, as a source may well write what only another was seen to; a marker whose shape differs between the
/// sources — media left out, a file attached, a poll — only against its own source's words.
/// </summary>
internal static partial class WhatsAppLanguages
{
    public static IReadOnlyList<WhatsAppLanguage> All { get; } = [Ukrainian.Language, English.Language, Russian.Language];

    // A file's language shows in the words WhatsApp writes whole — media left out, a deleted message, a call, the line
    // of encryption that opens a chat — and in the mark of an edit at a text's end.
    private static readonly FrozenDictionary<string, string[]> LanguagesOfWholeText = All
        .SelectMany(language => WholeTextsOf(language).Select(text => (Text: text, language.Code)))
        .GroupBy(pair => pair.Text, StringComparer.Ordinal)
        .ToFrozenDictionary(group => group.Key, group => group.Select(pair => pair.Code).Distinct().ToArray(), StringComparer.Ordinal);

    private static readonly (string Start, string Code)[] LanguagesOfLineStart = [.. All
        .SelectMany(language => language.Encryption.All.Concat(language.ChatWithSelf.All).Select(start => (start, language.Code)))];

    private static readonly (string End, string Code)[] LanguagesOfTextEnd = [.. All
        .SelectMany(language => language.Edited.All.Select(marker => (" " + marker, language.Code)))];

    private static readonly string[] ChatWithSelfStarts = [.. Everywhere(language => language.ChatWithSelf)];

    private static readonly string[] ServiceStarts = [.. Everywhere(language => language.Encryption), .. ChatWithSelfStarts];

    private static readonly Regex? GroupEventLine = WhatsAppTemplates.AnyOf(Everywhere(
        language => language.GroupCreated,
        language => language.MemberAdded,
        language => language.MemberLeft,
        language => language.MemberRemoved,
        language => language.JoinedByLink,
        language => language.AdminChanged,
        language => language.GroupRenamed,
        language => language.GroupIconChanged,
        language => language.GroupDescriptionChanged));

    // The longest words first: a template that says more wins over one it holds ("{by} removed {name} as admin" over
    // "{by} removed {name}"), and an admin's change is no member's.
    private static readonly (Regex Line, DtoMembershipEventType? Type)[] MembershipLines = [.. new (Func<WhatsAppLanguage, SourceWords> Key, DtoMembershipEventType? Type)[]
        {
            (language => language.AdminChanged, null),
            (language => language.MemberAdded, DtoMembershipEventType.Joined),
            (language => language.JoinedByLink, DtoMembershipEventType.Joined),
            (language => language.MemberRemoved, DtoMembershipEventType.Left),
            (language => language.MemberLeft, DtoMembershipEventType.Left),
            (language => language.GroupRenamed, DtoMembershipEventType.TitleChanged),
        }
        .SelectMany(pair => Everywhere(pair.Key).Distinct().Select(template => (Template: template, pair.Type)))
        .OrderByDescending(pair => WhatsAppTemplates.LiteralLengthOf(pair.Template))
        .Select(pair => (WhatsAppTemplates.Capturing(pair.Template), pair.Type))];

    private static readonly Regex? NamesSplit = WhatsAppTemplates.AlternativesOf(Everywhere(language => language.NamesJoinedBy));
    private static readonly FrozenSet<string> MorePeopleWords = SetOf(Everywhere(language => language.MorePeople));

    private static readonly Regex? OtherServiceLine = WhatsAppTemplates.AnyOf(Everywhere(
        language => language.Pinned,
        language => language.SecurityCodeChanged));

    private static readonly FrozenSet<string> WholeServiceLines = SetOf(Everywhere(
        language => language.SystemNotice,
        language => language.Call));

    private static readonly FrozenSet<string> WebCalls = SetOf(OfSource(WhatsAppSource.Web, language => language.Call));
    private static readonly string[] WebCallStarts = [.. WebCalls.Select(call => call[..^1] + ": ")];
    private static readonly FrozenSet<string> CutShortLines = SetOf(Everywhere(language => language.CutShort));
    private static readonly FrozenSet<string> DeletedTexts = SetOf(Everywhere(language => language.Deleted));
    private static readonly Regex? DeletedByAdminText = WhatsAppTemplates.AnyOf(Everywhere(language => language.DeletedByAdmin));
    private static readonly FrozenSet<string> MediaOmittedTexts = SetOf(Everywhere(language => language.MediaOmitted));
    private static readonly FrozenSet<string> WaitingTexts = SetOf(Everywhere(language => language.Waiting));
    private static readonly FrozenSet<string> NotExportedTexts = SetOf(Everywhere(language => language.NotExported));
    private static readonly Regex? OtherKindText = WhatsAppTemplates.AnyOf(Everywhere(language => language.OtherKind));
    private static readonly string[] InvitationStarts = [.. Everywhere(language => language.Invitation).Distinct()];
    private static readonly string[] ViewOnceStarts = [.. Everywhere(language => language.ViewOnce)];
    private static readonly FrozenSet<string> LiveLocationTexts = SetOf(Everywhere(language => language.LiveLocation));
    private static readonly string[] EditedEnds = [.. Everywhere(language => language.Edited).Distinct().Select(marker => " " + marker)];
    private static readonly string[] ForwardedStarts = [.. OfSource(WhatsAppSource.Web, language => language.Forwarded).Distinct().Select(marker => marker + " ")];
    private static readonly string[] MissedVoiceCalls = [.. Everywhere(language => language.MissedVoiceCall).Distinct()];
    private static readonly string[] MissedVideoCalls = [.. Everywhere(language => language.MissedVideoCall).Distinct()];
    private static readonly string[] MissedGroupCalls = [.. Everywhere(language => language.MissedGroupCall).Distinct()];
    private static readonly string[] VoiceCalls = [.. Everywhere(language => language.VoiceCall).Distinct()];
    private static readonly string[] VideoCalls = [.. Everywhere(language => language.VideoCall).Distinct()];
    private static readonly string[] SilencedVoiceCalls = [.. Everywhere(language => language.SilencedVoiceCall).Distinct()];
    private static readonly string[] GroupCalls = [.. Everywhere(language => language.GroupCall).Distinct()];
    private static readonly FrozenSet<string> CallSecondsWords = SetOf(Everywhere(language => language.CallSeconds));
    private static readonly FrozenSet<string> CallMinutesWords = SetOf(Everywhere(language => language.CallMinutes));
    private static readonly FrozenSet<string> CallHoursWords = SetOf(Everywhere(language => language.CallHours));
    private static readonly FrozenSet<string> CallsAnsweredElsewhere = SetOf(Everywhere(language => language.CallAnsweredElsewhere));
    private static readonly FrozenSet<string> YouNames = SetOf(Everywhere(language => language.You));
    private static readonly FrozenSet<string> SomeoneNames = SetOf(Everywhere(language => language.Someone));

    // Web quotes a poll by the name of its kind, untranslated.
    private const string QuotedPoll = "[poll_creation]";

    private static readonly FrozenDictionary<WhatsAppSource, SourceMarkers> Sources = Enum.GetValues<WhatsAppSource>()
        .ToFrozenDictionary(source => source, source => new SourceMarkers(source));

    /// <summary>The starts of the name of Android's text file, before the chat's name.</summary>
    public static IReadOnlyList<string> ChatFilePrefixes { get; } = [.. Everywhere(language => language.ChatFilePrefix).Distinct()];

    /// <summary>The starts of a file's name before the chat's name: iPhone's archive, Android's bare text.</summary>
    public static IReadOnlyList<string> FileNamePrefixes { get; } =
        [.. Everywhere(language => language.ArchiveNamePrefix, language => language.ChatFilePrefix).Distinct()];

    /// <summary>The kinds of media a reply's quote in <c>chat.md</c> may stand for, and their caption; null when the quote
    /// starts with no word of a kind of media.</summary>
    public static (IReadOnlyList<WhatsAppMedia> Kinds, string? Caption)? QuotedMediaOf(string quote)
    {
        if (quote == QuotedPoll)
            return ([WhatsAppMedia.Poll], null);

        var nameEnd = quote.IndexOf(": ", StringComparison.Ordinal);
        if (!Of(WhatsAppSource.Web).MediaNames.TryGetValue(nameEnd < 0 ? quote : quote[..nameEnd], out var media))
            return null;

        IReadOnlyList<WhatsAppMedia> kinds = media == WhatsAppMedia.Video ? [WhatsAppMedia.Video, WhatsAppMedia.Gif] : [media];
        return (kinds, nameEnd < 0 ? null : quote[(nameEnd + 2)..]);
    }

    /// <summary>The languages whose words of WhatsApp's own a text is; none for a text someone wrote.</summary>
    public static IEnumerable<string> LanguagesOf(string text)
    {
        if (LanguagesOfWholeText.TryGetValue(text, out var whole))
            return whole;

        foreach (var (start, code) in LanguagesOfLineStart)
        {
            if (text.StartsWith(start, StringComparison.Ordinal))
                return [code];
        }

        foreach (var (end, code) in LanguagesOfTextEnd)
        {
            if (text.EndsWith(end, StringComparison.Ordinal))
                return [code];
        }

        return [];
    }

    public static WhatsAppLanguage OfCode(string code) => All.First(language => language.Code == code);

    /// <summary>Of the words a file may name its owner by in place of a name.</summary>
    public static bool IsYou(string author) => YouNames.Contains(author);

    /// <summary>Of the words a line names the maker of a group's change by when it does not know them.</summary>
    public static bool IsSomeone(string name) => SomeoneNames.Contains(name);

    public static bool IsServiceLine(string line) =>
        StartsWithAny(line, ServiceStarts)
        || WholeServiceLines.Contains(line)
        || Matches(GroupEventLine, line)
        || Matches(OtherServiceLine, line);

    public static WhatsAppServiceKind ServiceKindOf(string line)
    {
        if (StartsWithAny(line, ChatWithSelfStarts))
            return WhatsAppServiceKind.ChatWithSelf;

        return Matches(GroupEventLine, line) ? WhatsAppServiceKind.GroupEvent : WhatsAppServiceKind.Other;
    }

    /// <param name="authors">Of the chat, each by the one form of the name: only a name someone wrote under tells "Ann, the
    /// plumber" from two people.</param>
    /// <returns>Null for a line that changes no group's members or title.</returns>
    public static WhatsAppMembership? MembershipOf(string line, IReadOnlySet<string> authors)
    {
        foreach (var (template, type) in MembershipLines)
        {
            if (template.Match(line) is not { Success: true } match)
                continue;

            if (type is not { } change)
                return null;

            var by = match.Groups["by"] is { Success: true } maker ? maker.Value : null;
            var members = match.Groups["name"] is { Success: true } named ? PeopleOf(named.Value, authors) : [];
            return change switch
            {
                DtoMembershipEventType.TitleChanged => new WhatsAppMembership(change, by, [], IsOfTheOwner: false, match.Groups["title"].Value),
                _ => new WhatsAppMembership(change, by, members, IsOfTheOwner: !match.Groups["name"].Success && by is not null, NewTitle: null),
            };
        }

        return null;
    }

    /// <summary>The whole text is a number, a space and one of the words: <c>3 contacts shared</c>.</summary>
    public static bool IsNumberThen(string text, IReadOnlySet<string> words)
    {
        var space = text.IndexOf(' ', StringComparison.Ordinal);
        return space > 0 && !text.AsSpan(0, space).ContainsAnyExceptInRange('0', '9') && words.Contains(text[(space + 1)..]);
    }

    /// <summary><c>[Call]</c>, or <c>[Call: …]</c> with words of its own about the call.</summary>
    public static bool IsWebCall(string line) => WebCalls.Contains(line) || (line.EndsWith(']') && StartsWithAny(line, WebCallStarts));

    public static bool IsCutShort(string line) => CutShortLines.Contains(line);

    public static bool IsDeleted(string text) => DeletedTexts.Contains(text);

    public static bool IsDeletedByAdmin(string text) => Matches(DeletedByAdminText, text);

    public static bool IsMediaOmitted(string text) => MediaOmittedTexts.Contains(text);

    public static bool IsWaiting(string text) => WaitingTexts.Contains(text);

    public static bool IsNotExported(string text) => NotExportedTexts.Contains(text);

    public static bool IsOfOtherKind(string text) => Matches(OtherKindText, text);

    public static bool IsInvitation(string text) => StartsWithAny(text, InvitationStarts);

    public static bool IsViewOnce(string text) => StartsWithAny(text, ViewOnceStarts);

    public static bool IsLiveLocation(string text) => LiveLocationTexts.Contains(text);

    /// <returns>The text without the marker, or null when it has none.</returns>
    public static string? WithoutEditedMarker(string text)
    {
        foreach (var end in EditedEnds)
        {
            if (text.EndsWith(end, StringComparison.Ordinal))
                return text[..^end.Length];
        }

        return null;
    }

    /// <inheritdoc cref="WithoutEditedMarker"/>
    public static string? WithoutForwardedMarker(string text)
    {
        foreach (var start in ForwardedStarts)
        {
            if (text.StartsWith(start, StringComparison.Ordinal))
                return text[start.Length..];
        }

        return null;
    }

    /// <param name="withOutcome">The words may go on after <c>, </c> with what the call came to: iPhone writes it so,
    /// marking its words as its own, while Android writes a call as the bare words, so after them a person wrote on.</param>
    public static WhatsAppCall? CallOf(string text, bool withOutcome) =>
        // The missed and the silenced ones first: their words hold a call's.
        CallStartingWith(text, MissedVoiceCalls, WhatsAppCallKind.Voice, isMissed: true, withOutcome)
        ?? CallStartingWith(text, MissedVideoCalls, WhatsAppCallKind.Video, isMissed: true, withOutcome)
        ?? CallStartingWith(text, MissedGroupCalls, WhatsAppCallKind.Group, isMissed: true, withOutcome)
        ?? CallStartingWith(text, SilencedVoiceCalls, WhatsAppCallKind.Voice, isMissed: true, withOutcome)
        ?? CallStartingWith(text, VoiceCalls, WhatsAppCallKind.Voice, isMissed: false, withOutcome)
        ?? CallStartingWith(text, VideoCalls, WhatsAppCallKind.Video, isMissed: false, withOutcome)
        ?? CallStartingWith(text, GroupCalls, WhatsAppCallKind.Group, isMissed: false, withOutcome);

    /// <returns>The seconds in one unit of a call's length the word names; null for a word of no unit any list knows.</returns>
    public static int? SecondsInCallUnit(string word) =>
        CallSecondsWords.Contains(word) ? 1
        : CallMinutesWords.Contains(word) ? 60
        : CallHoursWords.Contains(word) ? 3600
        : null;

    public static bool IsCallAnsweredElsewhere(string outcome) => CallsAnsweredElsewhere.Contains(outcome);

    public static SourceMarkers Of(WhatsAppSource source) => Sources[source];

    private static WhatsAppCall? CallStartingWith(string text, string[] starts, WhatsAppCallKind kind, bool isMissed, bool withOutcome)
    {
        foreach (var start in starts)
        {
            if (text.Length == start.Length && text.Equals(start, StringComparison.Ordinal))
                return new WhatsAppCall(kind, isMissed, Outcome: null);

            if (withOutcome && text.Length > start.Length + 2 && text.StartsWith(start, StringComparison.Ordinal) && text.AsSpan(start.Length).StartsWith(", "))
                return new WhatsAppCall(kind, isMissed, text[(start.Length + 2)..]);
        }

        return null;
    }

    private static bool StartsWithAny(string text, string[] starts)
    {
        foreach (var start in starts)
        {
            if (text.StartsWith(start, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool Matches(Regex? templates, string text) => templates is not null && templates.IsMatch(text);

    private static IEnumerable<string> Everywhere(params Func<WhatsAppLanguage, SourceWords>[] keys) =>
        All.SelectMany(language => keys.SelectMany(key => key(language).All));

    private static IEnumerable<string> OfSource(WhatsAppSource source, Func<WhatsAppLanguage, SourceWords> key) =>
        All.SelectMany(language => key(language)[source].Items);

    private static FrozenSet<string> SetOf(IEnumerable<string> items) => items.ToFrozenSet(StringComparer.Ordinal);

    private static IEnumerable<string> WholeTextsOf(WhatsAppLanguage language) =>
        new[]
        {
            language.MediaOmitted, language.PhotoOmitted, language.VideoOmitted, language.AudioOmitted, language.VoiceOmitted,
            language.VideoMessageOmitted, language.GifOmitted, language.StickerOmitted, language.ContactOmitted, language.LocationOmitted,
            language.Deleted, language.Waiting, language.NotExported, language.MissedVoiceCall, language.MissedVideoCall, language.SystemNotice, language.Call,
        }.SelectMany(words => words.All);

    // "A, B and 2 others": the people named, without those only counted. An author's name may hold a comma or an "and" of
    // its own, so the longest one that begins at a name is taken whole.
    private static List<string> PeopleOf(string names, IReadOnlySet<string> authors)
    {
        if (NamesSplit is null)
            return [names];

        List<Range> parts = [];
        foreach (var part in NamesSplit.EnumerateSplits(names))
            parts.Add(part);

        List<string> people = [];
        for (var next = 0; next < parts.Count;)
        {
            var first = next;
            var last = Enumerable.Range(first, parts.Count - first)
                .LastOrDefault(at => authors.Contains(WhatsAppNames.Normalized(names[parts[first].Start..parts[at].End])), first);
            people.Add(names[parts[first].Start..parts[last].End]);
            next = last + 1;
        }

        return [.. people.Where(person => person.Length > 0 && !IsNumberThen(person, MorePeopleWords))];
    }
}
