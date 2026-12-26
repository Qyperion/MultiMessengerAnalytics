using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;

namespace MultiMessengerAnalytics.Application.Workflows;

/// <summary>What a page says about a load that ended in an exception.</summary>
public static class LoadFailureReason
{
    public static string Of(Exception exception) => SessionEndIn(exception) is { } ended
        ? SessionEnded(ended.MessengerName)
        : exception.GetBaseException() switch
        {
            (ThrottleWaitTooLongException or RetriesExhaustedException) and var wordedForPeople => wordedForPeople.Message,
            var cause => $"The load stopped with an error: {cause.Message}",
        };

    public static string SessionEnded(string messengerName) => $"{messengerName} ended this session. Sign in again to go on.";

    /// <summary>Searched along the inner exceptions: the provider's own error stays inside it for the log.</summary>
    public static ProviderSessionEndedException? SessionEndIn(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is ProviderSessionEndedException ended)
                return ended;
        }

        return null;
    }
}
