using MultiMessengerAnalytics.ConversationProvider.Diagnostics;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;

public sealed class LiteDbApiCallLog(DiagnosticsDbStore store) : IApiCallRecorder, IApiCallLog
{
    public void Record(ApiCallRecord record) => store.EnqueueApiCall(record);

    public IReadOnlyList<ApiCallRecord> Query(ApiCallLogQuery filter) => store.QueryApiCalls(filter);

    public int Count() => store.CountApiCalls();

    public void Clear() => store.ClearApiCalls();
}
