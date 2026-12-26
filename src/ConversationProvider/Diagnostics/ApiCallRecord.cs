namespace MultiMessengerAnalytics.ConversationProvider.Diagnostics;

/// <summary><see cref="DurationMs"/> includes provider-internal FLOOD_WAIT sleeps but not client throttling.</summary>
public sealed class ApiCallRecord
{
    public long Id { get; set; }
    public DateTime TimestampUtc { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string? SessionId { get; set; }
    public string Operation { get; set; } = string.Empty;
    public string? Parameters { get; set; }
    public long DurationMs { get; set; }
    public ApiCallStatus Status { get; set; }
    public string? Detail { get; set; }
}
