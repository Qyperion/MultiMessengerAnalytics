using MultiMessengerAnalytics.ConversationProvider.FileImport;

namespace MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

/// <summary>What an import met and passed over or left as it was; none of it stops the import.</summary>
internal class MetaDiagnostics
{
    public SortedSet<string> UnknownKeys { get; } = new(StringComparer.Ordinal);

    /// <summary>Without participants, or in a folder whose name ends in no chat id.</summary>
    public int SkippedUnknownChats { get; set; }

    /// <summary>Requests from people the account never accepted, and the chats Messenger filtered out of them.</summary>
    public int SkippedMessageRequests { get; set; }

    public int SkippedLargeGroups { get; set; }
    public int SkippedUnclearChats { get; set; }

    /// <summary>Chats left with no message of a person once Meta's own lines and the messages taken back are dropped.</summary>
    public int EmptyChats { get; set; }

    public int ServiceLines { get; set; }
    public int UnsentMessages { get; set; }

    /// <summary>What the summary says the import passed over; the reader adds the owner and what else it counted.</summary>
    public ExportSummary Summary() => new()
    {
        SkippedUnknownChats = SkippedUnknownChats,
        SkippedMessageRequests = SkippedMessageRequests,
        SkippedLargeGroups = SkippedLargeGroups,
        SkippedUnclearChats = SkippedUnclearChats,
        EmptyChats = EmptyChats,
        UnknownKeys = [.. UnknownKeys],
        ServiceLines = ServiceLines,
        UnsentMessages = UnsentMessages,
    };
}
