using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Services;

public interface IDataProviderLocator
{
    /// <param name="ownApiCredentials">Ignored once the session's provider is built.</param>
    Task<IDataProvider> Locate(
        string sessionId,
        string providerName,
        bool shouldBeAuthorized = true,
        ApiCredentials? ownApiCredentials = null,
        CancellationToken cancellationToken = default);
}
