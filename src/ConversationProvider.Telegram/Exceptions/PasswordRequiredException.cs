namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Exceptions;

public class PasswordRequiredException : Exception
{
    public string? Hint { get; init; }

    public PasswordRequiredException()
        : base("Two-factor authentication is required. Please provide the password.")
    {
    }
}
