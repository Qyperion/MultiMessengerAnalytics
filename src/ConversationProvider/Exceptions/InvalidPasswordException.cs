namespace MultiMessengerAnalytics.ConversationProvider.Exceptions;

public class InvalidPasswordException : Exception
{
    private const string DefaultMessage = "The password is incorrect.";

    public InvalidPasswordException()
        : base(DefaultMessage)
    {
    }
}
