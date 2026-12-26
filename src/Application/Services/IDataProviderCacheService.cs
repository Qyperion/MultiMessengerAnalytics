using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.Application.Services;

public interface IDataProviderCacheService
{
    IDataProvider? LoadDataProvider(string sessionId);

    /// <returns>False once the host is stopping: the cache takes no more providers and the caller keeps the
    /// release of this one.</returns>
    bool TrySaveDataProvider(IDataProvider dataProvider, string sessionId);

    void RemoveDataProvider(string sessionId);
}
