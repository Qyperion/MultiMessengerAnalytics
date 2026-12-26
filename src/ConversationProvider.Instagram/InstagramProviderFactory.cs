using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport;

namespace MultiMessengerAnalytics.ConversationProvider.Instagram;

public class InstagramProviderFactory : MetaExportProviderFactory
{
    public override string ProviderName => InstagramConversationProviderInfo.Name;

    protected override FileImportDataProvider Open(IConversationProviderCache cache) => new InstagramDataProvider(cache);
}
