using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Text;

using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.WhatsApp;

internal static class WhatsAppSummaryWording
{
    /// <summary>What the reader kept as it was — an attachment the export left out, a message that came late, an album's
    /// line — is no skip.</summary>
    public static FileImportSummary Of(ExportSummary summary) => FileImportSkips.SummaryOf(summary, SkippedOf(summary), CutShortOf(summary));

    private static IEnumerable<FileImportSkip> SkippedOf(ExportSummary summary) =>
    [
        FileImportSkips.LargeGroups(summary.SkippedLargeGroups),
        FileImportSkips.EmptyChats(summary.EmptyChats) with
        {
            AsOnlyChat = "This chat holds no message to analyze: only lines WhatsApp wrote itself and deleted messages.",
        },
        new(summary.AdminDeletedMessages, "message deleted by an admin", "messages deleted by an admin",
            "An admin deleted such a message for everyone, and the export keeps only a line saying so under its author's name."),
        new(summary.ServiceLines, "line WhatsApp wrote itself", "lines WhatsApp wrote itself",
            "WhatsApp writes lines of its own among the messages, such as that the chat is encrypted or that a security code changed."),
    ];

    private static IEnumerable<FileImportSkip> CutShortOf(ExportSummary summary) =>
    [
        new(summary.TruncatedChats, "chat without its oldest messages", "chats without their oldest messages",
            string.Create(CultureInfo.InvariantCulture,
                $"WhatsApp Web exports only the newest {WhatsAppConversationProviderInfo.WebExportNewestMessages:N0} messages of a chat.")),
        new(summary.TruncatedTexts, "message too long to read whole", "messages too long to read whole",
            string.Create(CultureInfo.InvariantCulture,
                $"A line of such a message is longer than {TextLineReader.DefaultMaxLineMegabytes} MB, so only its start is kept.")),
        FileImportSkips.DeletedForEveryone(summary.UnsentMessages),
        new(summary.UnknownMarkerMessages, "message in words the app does not know", "messages in words the app does not know",
            UnknownWordsReason(summary.UnknownMessageTypes)),
        new(summary.GroupsWithUnreadMemberEvents, "group whose joins and leaves the app does not read",
            "groups whose joins and leaves the app does not read",
            "The app does not know every word WhatsApp writes for joining and leaving a group in this file's language, so it reads none of them: they stay among the lines WhatsApp wrote itself, and Members shows no history of such a group."),
        new(summary.UnreadCalls, "call the app does not read", "calls the app does not read",
            "Android writes only missed calls, and WhatsApp Web calls of no kind. An iPhone writes each call with its kind and length, but the app reads them only in a language whose words for calls it knows. Such calls stay among the lines WhatsApp wrote itself."),
        new(summary.GuessedDateOrderChats, "chat whose dates read day first and month first alike",
            "chats whose dates read day first and month first alike",
            "Every date in such a chat falls on the 1st to the 12th, so the app went by how the dates are written. Dates that look months off mean the phone writes them the other way round."),
        new(summary.UnlinkedReplies, "reply whose quoted message was not found", "replies whose quoted message was not found",
            "WhatsApp Web names the message a reply answers only by its words, and no earlier message of its author says them, so such a reply counts as a message of its own."),
        new(summary.UnmatchedReplyChats, "chat whose replies could not be read", "chats whose replies could not be read",
            "The second text of WhatsApp Web's archive, which names what each reply answers, does not match the chat line for line, so the chat is analyzed without replies."),
    ];

    private static string UnknownWordsReason(IReadOnlyList<string> markers) =>
        "The app knows WhatsApp's words in this file's language only in part, so it keeps such messages as written, or as attachments of an unknown kind"
        + (markers is [var first, ..] ? $", such as “{first}”." : ".");
}
