namespace MultiMessengerAnalytics.ConversationProvider.Diagnostics;

public sealed class ApiCallLogQuery
{
    public ApiCallStatus? Status { get; init; }
    public string? OperationContains { get; init; }
    public int Take { get; init; } = 200;
}
