using MultiMessengerAnalytics.ConversationProvider.Diagnostics;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class RecordingApiCallRecorder : IApiCallRecorder
{
    public List<ApiCallRecord> Records { get; } = [];

    public void Record(ApiCallRecord record) => Records.Add(record);
}
