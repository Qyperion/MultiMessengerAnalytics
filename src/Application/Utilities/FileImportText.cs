using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

namespace MultiMessengerAnalytics.Application.Utilities;

public static class FileImportText
{
    /// <summary>Empty when the import took nothing.</summary>
    public static string Taken(FileImportSummary summary) => TextList.JoinWithAnd(
    [
        .. Counted(
            (summary.PrivateChats, "private chat", null),
            (summary.Groups, "group", null),
            (summary.Channels, "channel", null)),
    ]);

    /// <summary>Null when the import took no join, leave or rename.</summary>
    public static string? GroupEvents(FileImportSummary summary) => summary.MemberEvents > 0
        ? NumberFormat.Quantity(summary.MemberEvents, "join, leave or rename", "joins, leaves and renames")
        : null;

    public const string GroupEventsReason = "They make up a group's history on Members and are not counted as messages.";

    /// <summary>Null when the import passed nothing over.</summary>
    public static string? Skipped(FileImportSummary summary) => Listed(summary.Skipped);

    /// <summary>A sentence for every kind <see cref="Skipped"/> names.</summary>
    public static string SkippedReason(FileImportSummary summary) => Reasons(summary.Skipped);

    /// <summary>Null when the import kept everything whole.</summary>
    public static string? CutShort(FileImportSummary summary) => Listed(summary.CutShort);

    /// <summary>A sentence for every kind <see cref="CutShort"/> names.</summary>
    public static string CutShortReason(FileImportSummary summary) => Reasons(summary.CutShort);

    /// <summary>Null when no group of the import may be one kept already.</summary>
    public static string? KeptTwice(FileImportSummary summary) => summary.GroupsMaybeKeptTwice.Count == 0
        ? null
        : string.Join(' ', summary.GroupsMaybeKeptTwice.Select(name =>
            $"“{name}” may be the same group as the “{name}” added before: a group gets a new id when it is upgraded to a supergroup. Both are kept."));

    /// <summary>Null for an export of one file, or a guide that does not name the files of one of several.</summary>
    public static FileImportParts? Parts(FileImportSummary summary, FileImportGuide? guide)
    {
        if (guide is not { Ways.Count: > 1 } || summary.Parts.Count == 0)
            return null;

        var absent = guide.Ways.Where(way => !summary.Parts.Contains(way.Part)).ToList();
        IEnumerable<string> notes = absent.Select(way => way.Absent);
        if (summary.JoinedChats > 0)
            notes = notes.Append(Joined(summary.JoinedChats, guide.Ways.Count));

        return new FileImportParts([.. guide.Ways.Where(way => summary.Parts.Contains(way.Part)).Select(way => way.Title)], absent, string.Join(' ', notes));
    }

    /// <summary>The files chosen together that the import did not take, each with why in the guide's words.</summary>
    public static IReadOnlyList<FileImportLeftOutLine> LeftOut(FileImportSummary summary, FileImportGuide? guide) =>
    [
        .. summary.LeftOut.Select(file => new FileImportLeftOutLine(
            NameOf(file), guide is null ? file.Reason.Message : SignInErrorText.Describe(file.Reason, guide))),
    ];

    /// <summary>The file's name, with its place among those chosen when another of them has the same name.</summary>
    public static string NameOf(FileImportLeftOut file) => file.Place is { } place
        ? $"{file.FileName} (file {NumberFormat.Integer(place.Number)} of {NumberFormat.Integer(place.Count)})"
        : file.FileName;

    public static string Read(FileImportProgress progress) =>
        $"{NumberFormat.Quantity(progress.Messages, "message")} in {NumberFormat.Quantity(progress.Conversations, "chat")}";

    /// <summary>Whole percent of the file read; null when the upload did not say how long the file is.</summary>
    public static int? PercentRead(FileImportProgress progress) =>
        progress.TotalBytes is > 0 and var total
            ? (int)Math.Clamp(Math.Floor(progress.BytesRead * 100.0 / total), 0, 100)
            : null;

    private static string Joined(int chats, int parts)
    {
        var archives = parts == 2 ? "both archives" : "more than one archive";
        return chats == 1
            ? $"{NumberFormat.Quantity(chats, "chat")} is in {archives} and is joined into one."
            : $"{NumberFormat.Quantity(chats, "chat")} are in {archives}; each is joined into one.";
    }

    private static string? Listed(IReadOnlyList<FileImportSkip> kinds)
    {
        var counted = Counted([.. kinds.Select(kind => (kind.Count, kind.Singular, kind.Plural))]).ToList();
        return counted.Count == 0 ? null : TextList.JoinWithAnd(counted);
    }

    private static string Reasons(IReadOnlyList<FileImportSkip> kinds) =>
        string.Join(' ', kinds.Where(kind => kind.Count > 0).Select(kind => kind.Reason));

    private static IEnumerable<string> Counted(params (int Count, string Singular, string? Plural)[] kinds) =>
        kinds.Where(kind => kind.Count > 0).Select(kind => NumberFormat.Quantity(kind.Count, kind.Singular, kind.Plural));
}
