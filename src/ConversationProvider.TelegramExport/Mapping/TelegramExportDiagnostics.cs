namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport.Mapping;

/// <summary>What an import met and could not use; none of it stops the import.</summary>
internal sealed class TelegramExportDiagnostics
{
    public SortedSet<string> UnknownChatTypes { get; } = new(StringComparer.Ordinal);
    public SortedSet<string> UnknownMessageTypes { get; } = new(StringComparer.Ordinal);
    public SortedSet<string> UnknownActions { get; } = new(StringComparer.Ordinal);
    public SortedSet<string> UnknownEntityTypes { get; } = new(StringComparer.Ordinal);
}
