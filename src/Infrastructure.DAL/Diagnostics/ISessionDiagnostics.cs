namespace MultiMessengerAnalytics.Infrastructure.DAL.Diagnostics;

/// <summary>What the diagnostics log holds of one account's session. It is not encrypted, and it names chats.</summary>
public interface ISessionDiagnostics
{
    /// <summary>For good: a run or a call of the session that ends later is not written either.</summary>
    void ClearOfSession(string sessionId);
}
