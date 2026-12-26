namespace MultiMessengerAnalytics.ConversationProvider.Exceptions;

/// <summary>The messenger no longer knows the session the provider was opened with — it was ended on another device or
/// expired: every later call fails the same way, so no try helps, only a new sign-in.</summary>
/// <param name="messengerName">Starts the sentence that tells the user the session ended.</param>
public sealed class ProviderSessionEndedException(string messengerName, Exception innerException)
    : Exception(innerException.Message, innerException)
{
    public string MessengerName { get; } = messengerName;
}
