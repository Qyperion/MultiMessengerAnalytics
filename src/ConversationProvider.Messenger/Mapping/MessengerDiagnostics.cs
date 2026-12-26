using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

namespace MultiMessengerAnalytics.ConversationProvider.Messenger.Mapping;

internal sealed class MessengerDiagnostics : MetaDiagnostics
{
    public SortedSet<string> UnknownMessageTypes { get; } = new(StringComparer.Ordinal);
}
