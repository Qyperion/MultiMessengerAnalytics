using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>What an import passes over the same way whatever its format, in the same words, and the summary a format's
/// own words go into.</summary>
public static class FileImportSkips
{
    /// <summary>What the user is told a file held: the chat with oneself among the private chats, and of what the reader
    /// passed over or kept cut short only the kinds the file had something of, in the order given.</summary>
    public static FileImportSummary SummaryOf(ExportSummary summary, IEnumerable<FileImportSkip> skipped, IEnumerable<FileImportSkip>? cutShort = null) =>
        new()
        {
            PrivateChats = summary.PrivateChats + (summary.HasSavedMessages ? 1 : 0),
            Groups = summary.Groups,
            Messages = summary.Messages,
            LatestMessageDate = summary.LatestMessageDate,
            IsSingleChat = summary.IsSingleChat,
            Skipped = [.. skipped.Where(skip => skip.Count > 0)],
            CutShort = [.. (cutShort ?? []).Where(cut => cut.Count > 0)],
        };

    /// <summary>For a file that holds none of the chats the app analyzes.</summary>
    public static readonly string ChatsAnalyzed = string.Create(
        CultureInfo.InvariantCulture, $"Chats with people and groups of up to {ProviderLimits.MaxGroupMembers} members are analyzed.");

    private static readonly string LargeGroup = string.Create(CultureInfo.InvariantCulture, $"group over {ProviderLimits.MaxGroupMembers} members");
    private static readonly string LargeGroupsPlural = string.Create(CultureInfo.InvariantCulture, $"groups over {ProviderLimits.MaxGroupMembers} members");

    private static readonly string LargeGroupAsOnlyChat = string.Create(
        CultureInfo.InvariantCulture,
        $"This chat is a group of more than {ProviderLimits.MaxGroupMembers} members, larger than the groups this app analyzes.");

    public static FileImportSkip LargeGroups(int count) =>
        new(count, LargeGroup, LargeGroupsPlural, "These groups are larger than the groups this app analyzes.") { AsOnlyChat = LargeGroupAsOnlyChat };

    public static FileImportSkip UnknownChats(int count) =>
        new(count, "chat of an unknown kind", "chats of an unknown kind", "A chat of a kind the app does not know cannot be read.");

    public static FileImportSkip UnclearChats(int count) =>
        new(count, "chat with an unclear partner", "chats with an unclear partner", "The export does not tell who the other person in such a chat is.");

    public static FileImportSkip EmptyChats(int count) =>
        new(count, "chat with no messages", "chats with no messages", "Such a chat holds nothing to analyze.");

    /// <summary>Kept cut short: only who unsent it and when.</summary>
    public static FileImportSkip UnsentMessages(int count) =>
        new(count, "unsent message", Plural: null, "Of a message unsent for everyone the export keeps only who unsent it and when.");

    /// <summary>Kept cut short: only who deleted it and when.</summary>
    public static FileImportSkip DeletedForEveryone(int count) =>
        new(count, "message deleted for everyone", "messages deleted for everyone",
            "Of a message its author deleted for everyone the export keeps only who deleted it and when.");
}
