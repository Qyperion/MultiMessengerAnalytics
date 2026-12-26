namespace MultiMessengerAnalytics.ConversationProvider.Diagnostics;

public interface IApiCallLog
{
    IReadOnlyList<ApiCallRecord> Query(ApiCallLogQuery filter);
    int Count();
    void Clear();
}
