using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport;

namespace MultiMessengerAnalytics.ConversationProvider.Instagram;

internal static class InstagramSummaryWording
{
    /// <summary>A notice of a reaction is no skip: the reaction it repeats is kept on its message.</summary>
    public static FileImportSummary Of(ExportSummary summary) =>
        FileImportSkips.SummaryOf(summary, SkippedOf(summary), [FileImportSkips.UnsentMessages(summary.UnsentMessages)]);

    private static IEnumerable<FileImportSkip> SkippedOf(ExportSummary summary) =>
    [
        new(summary.SkippedMessageRequests, "message request", Plural: null, "Message requests are chats from people you never accepted."),
        FileImportSkips.LargeGroups(summary.SkippedLargeGroups),
        FileImportSkips.UnclearChats(summary.SkippedUnclearChats),
        FileImportSkips.UnknownChats(summary.SkippedUnknownChats),
        FileImportSkips.EmptyChats(summary.EmptyChats),
        new(summary.ServiceLines, "line Instagram wrote itself", "lines Instagram wrote itself",
            "Instagram writes lines of its own among the messages, such as that a call started or the theme changed; none of them is a message of a person."),
    ];
}
