using MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class RecordingSessionDiagnostics : ISessionDiagnostics
{
    public List<string> ClearedSessions { get; } = [];

    public void ClearOfSession(string sessionId) => ClearedSessions.Add(sessionId);
}
