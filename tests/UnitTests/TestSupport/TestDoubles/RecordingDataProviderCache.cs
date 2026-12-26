using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class RecordingDataProviderCache : IDataProviderCacheService
{
    public List<string> RemovedSessionIds { get; } = [];

    public IDataProvider? LoadDataProvider(string sessionId) => null;
    public bool TrySaveDataProvider(IDataProvider dataProvider, string sessionId) => true;
    public void RemoveDataProvider(string sessionId) => RemovedSessionIds.Add(sessionId);
}
