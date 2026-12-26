namespace MultiMessengerAnalytics.ConversationProvider.Exceptions;

public class SignInRejectedException(SignInRejection reason, Exception? innerException = null)
    : Exception($"The provider rejected the sign-in: {reason}.", innerException)
{
    public SignInRejection Reason { get; } = reason;

    public TimeSpan? RetryAfter { get; init; }

    /// <summary>Worded for people; set for <see cref="SignInRejection.UnsupportedStep"/>.</summary>
    public string? Step { get; init; }
}
