using MultiMessengerAnalytics.ConversationProvider.FileImport;

namespace MultiMessengerAnalytics.ConversationProvider.Signal;

public class SignalProviderFactory : FileImportProviderFactory
{
    public override string ProviderName => SignalConversationProviderInfo.Name;

    protected override FileImportDataProvider Open(IConversationProviderCache cache) => new SignalDataProvider(cache);
}
