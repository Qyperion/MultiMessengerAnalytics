using MultiMessengerAnalytics.ConversationProvider.FileImport;

namespace MultiMessengerAnalytics.ConversationProvider.Signal.Mapping;

/// <summary>What an import met and passed over or kept as it was; none of it stops the import.</summary>
internal sealed class SignalDiagnostics
{
    public SortedSet<string> UnknownFrames { get; } = new(StringComparer.Ordinal);
    public SortedSet<string> UnknownKeys { get; } = new(StringComparer.Ordinal);
    public SortedSet<string> UnknownChatTypes { get; } = new(StringComparer.Ordinal);
    public SortedSet<string> UnknownMessageTypes { get; } = new(StringComparer.Ordinal);
    public SortedSet<string> UnknownActions { get; } = new(StringComparer.Ordinal);
    public SortedSet<string> UnknownValues { get; } = new(StringComparer.Ordinal);

    public int SkippedServiceChats { get; set; }
    public int SkippedLargeGroups { get; set; }

    /// <summary>Chats of a recipient the file does not list or that cannot be a chat, and a second chat with the same
    /// person or group.</summary>
    public int SkippedUnknownChats { get; set; }

    public int EmptyChats { get; set; }
    public int UnsentMessages { get; set; }
    public int AdminDeletedMessages { get; set; }
    public int ServiceLines { get; set; }
    public int TruncatedTexts { get; set; }
    public int UnlinkedReplies { get; set; }

    public void NoteUnknownValue(string field, string value) => UnknownValues.Add($"{field}={value}");

    public ExportSummary ToSummary() => new()
    {
        SkippedServiceChats = SkippedServiceChats,
        SkippedLargeGroups = SkippedLargeGroups,
        SkippedUnknownChats = SkippedUnknownChats,
        EmptyChats = EmptyChats,
        UnsentMessages = UnsentMessages,
        AdminDeletedMessages = AdminDeletedMessages,
        ServiceLines = ServiceLines,
        TruncatedTexts = TruncatedTexts,
        UnlinkedReplies = UnlinkedReplies,
        UnknownFrames = [.. UnknownFrames],
        UnknownKeys = [.. UnknownKeys],
        UnknownChatTypes = [.. UnknownChatTypes],
        UnknownMessageTypes = [.. UnknownMessageTypes],
        UnknownActions = [.. UnknownActions],
        UnknownValues = [.. UnknownValues],
    };
}
