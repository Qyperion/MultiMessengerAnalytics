using MultiMessengerAnalytics.ConversationProvider.Exceptions;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>Every try of a call ended in what its provider calls passing: throttling or a broken connection. The
/// message is user-facing, as a failed chat's reason is the innermost exception's, so the last failure is not carried
/// inside: it is in the log.</summary>
public sealed class RetriesExhaustedException : Exception
{
    private RetriesExhaustedException(string message)
        : base(message)
    {
    }

    /// <returns>Null for a failure no provider put into words of its own kind: its message tells more than a
    /// sentence about the connection would.</returns>
    public static RetriesExhaustedException? After(Exception lastFailure) => lastFailure switch
    {
        ProviderThrottledException throttled => new RetriesExhaustedException(
            $"{throttled.MessengerName} keeps asking to slow down — please try again later."),
        TransientProviderException => new RetriesExhaustedException(
            "The connection kept breaking — please try again later."),
        _ => null,
    };
}
