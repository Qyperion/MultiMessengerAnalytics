namespace MultiMessengerAnalytics.ConversationProvider.Exceptions;

/// <summary>The messenger answered a call with a demand to slow down: the same call made before
/// <see cref="RetryAfter"/> has passed only lengthens the wait.</summary>
/// <param name="messengerName">Starts the sentence that tells the user of a wait too long to sit out.</param>
/// <param name="retryAfter">Null when the messenger did not say how long.</param>
public sealed class ProviderThrottledException(string messengerName, TimeSpan? retryAfter, Exception innerException)
    : Exception(innerException.Message, innerException)
{
    public string MessengerName { get; } = messengerName;

    public TimeSpan? RetryAfter { get; } = retryAfter;
}
