using MultiMessengerAnalytics.ConversationProvider.FileImport;

namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport;

public class TelegramExportProviderFactory : FileImportProviderFactory
{
    public override string ProviderName => TelegramExportConversationProviderInfo.Name;

    protected override FileImportDataProvider Open(IConversationProviderCache cache) => new TelegramExportDataProvider(cache);
}
