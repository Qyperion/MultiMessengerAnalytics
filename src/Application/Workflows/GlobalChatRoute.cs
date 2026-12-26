namespace MultiMessengerAnalytics.Application.Workflows;

public enum GlobalChatRoute
{
    /// <summary>Fresh summary, unresolved chat, or a failure recorded at classification time.</summary>
    Skip,

    /// <summary>Schema or settings changed only: re-summarize from cache, or re-download if uncached; a chat out of the
    /// conversation lists only from cache.</summary>
    Recompute,

    /// <summary>New messages, or no summary yet.</summary>
    Download,
}
