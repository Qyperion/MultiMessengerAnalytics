using MultiMessengerAnalytics.ConversationProvider.Diagnostics;

namespace MultiMessengerAnalytics.ConversationProvider.Synthetic;

public class SyntheticProviderFactory(IApiCallRecorder recorder) : IDataProviderFactory
{
    public string ProviderName => SyntheticConversationProviderInfo.Name;

    public async Task<IDataProvider> Create(string sessionId, IConversationProviderCache cache, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(sessionId);
        ArgumentNullException.ThrowIfNull(cache);

        cancellationToken.ThrowIfCancellationRequested();
        return await SyntheticDataProvider.OpenAsync(sessionId, cache, recorder).ConfigureAwait(false);
    }
}
