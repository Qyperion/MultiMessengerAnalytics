namespace MultiMessengerAnalytics.ConversationProvider;

public interface IDataProviderFactory
{
    string ProviderName { get; }

    Task<IDataProvider> Create(string sessionId, IConversationProviderCache cache, CancellationToken cancellationToken = default);
}
