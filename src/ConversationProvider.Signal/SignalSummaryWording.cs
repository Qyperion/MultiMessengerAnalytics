using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport;

namespace MultiMessengerAnalytics.ConversationProvider.Signal;

internal static class SignalSummaryWording
{
    /// <summary>What the reader kept as it was — an attachment the export left out, a message that came late, a key or a
    /// kind it read past — is no skip.</summary>
    public static FileImportSummary Of(ExportSummary summary) => FileImportSkips.SummaryOf(summary, SkippedOf(summary), CutShortOf(summary));

    private static IEnumerable<FileImportSkip> SkippedOf(ExportSummary summary) =>
    [
        new(summary.SkippedServiceChats, "Signal's own release notes chat", "Signal's own release notes chats",
            "Signal writes its news to this chat; no person writes in it."),
        FileImportSkips.LargeGroups(summary.SkippedLargeGroups),
        FileImportSkips.UnknownChats(summary.SkippedUnknownChats),
        FileImportSkips.EmptyChats(summary.EmptyChats),
        new(summary.AdminDeletedMessages, "message deleted by an admin", "messages deleted by an admin",
            "An admin deleted such a message for everyone, and the export keeps only a trace of it."),
    ];

    private static IEnumerable<FileImportSkip> CutShortOf(ExportSummary summary) =>
    [
        new(summary.TruncatedTexts, "long message", Plural: null,
            "Signal had not downloaded the whole text of such a message, so the export keeps its first 2 KB."),
        FileImportSkips.DeletedForEveryone(summary.UnsentMessages),
    ];
}
