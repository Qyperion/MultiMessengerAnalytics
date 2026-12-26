using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport;

namespace MultiMessengerAnalytics.ConversationProvider.Messenger;

internal static class MessengerSummaryWording
{
    /// <summary>What the reader kept as it was — a chat of one part only, an attachment the export left out, a key or a type
    /// it read past — is no skip.</summary>
    public static FileImportSummary Of(ExportSummary summary) =>
        FileImportSkips.SummaryOf(summary, SkippedOf(summary), [FileImportSkips.UnsentMessages(summary.UnsentMessages)]);

    private static IEnumerable<FileImportSkip> SkippedOf(ExportSummary summary) =>
    [
        new(summary.SkippedMessageRequests, "message request", Plural: null,
            "Message requests are chats from people you never accepted; the chats Messenger filtered out of them are skipped too."),
        FileImportSkips.LargeGroups(summary.SkippedLargeGroups),
        FileImportSkips.UnclearChats(summary.SkippedUnclearChats),
        FileImportSkips.UnknownChats(summary.SkippedUnknownChats),
        FileImportSkips.EmptyChats(summary.EmptyChats),
        new(summary.ServiceLines, "line Messenger wrote itself", "lines Messenger wrote itself",
            "Messenger writes lines of its own among the messages, such as that you became friends; none of them is a message of a person."),
        new(summary.SeamDuplicates, "repeated message", Plural: null, "Both archives held these messages, so each is kept once."),
    ];
}
