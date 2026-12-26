using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport;

namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport;

internal static class TelegramExportSummaryWording
{
    public static FileImportSummary Of(ExportSummary summary)
    {
        var described = FileImportSkips.SummaryOf(summary, SkippedOf(summary));
        return described with { PrivateChats = described.PrivateChats + summary.BotChats, Channels = summary.Channels };
    }

    private static IEnumerable<FileImportSkip> SkippedOf(ExportSummary summary) =>
    [
        FileImportSkips.LargeGroups(summary.SkippedLargeGroups),
        new(summary.SkippedOwnMessagesGroups, "supergroup with only your messages", "supergroups with only your messages",
            "An export made with “Only my messages” ticked holds nothing else of a group."),
        new(summary.SkippedLeftChats, "chat you left", "chats you left", "Of a chat you left, an export keeps only your own messages."),
        new(summary.SkippedServiceChats, "chat Telegram itself keeps", "chats Telegram itself keeps",
            "In “Replies” and “Verification codes” Telegram gathers answers to your comments and codes from other services."),
        FileImportSkips.UnknownChats(summary.SkippedUnknownChats),
        FileImportSkips.EmptyChats(summary.EmptyChats) with
        {
            Reason = "Such a chat holds nothing to analyze: no one wrote in it, only lines of the service such as a pin or a new photo.",
            AsOnlyChat = "This chat holds no message to analyze: only lines of the service, such as a pin or a new photo.",
        },
    ];
}
