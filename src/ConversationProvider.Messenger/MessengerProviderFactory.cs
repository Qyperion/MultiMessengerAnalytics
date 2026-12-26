using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport;

namespace MultiMessengerAnalytics.ConversationProvider.Messenger;

public class MessengerProviderFactory : MetaExportProviderFactory
{
    public override string ProviderName => MessengerConversationProviderInfo.Name;

    protected override FileImportDataProvider Open(IConversationProviderCache cache) => new MessengerDataProvider(cache);
}
