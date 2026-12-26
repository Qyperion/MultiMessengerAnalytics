namespace MultiMessengerAnalytics.ConversationProvider.Diagnostics;

/// <summary>Implementations must be non-blocking and thread-safe: <see cref="Record"/> runs on every call.</summary>
public interface IApiCallRecorder
{
    void Record(ApiCallRecord record);
}
