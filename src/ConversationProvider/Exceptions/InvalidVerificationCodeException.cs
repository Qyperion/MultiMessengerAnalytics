namespace MultiMessengerAnalytics.ConversationProvider.Exceptions;

public class InvalidVerificationCodeException : Exception
{
    private const string DefaultMessage = "The verification code is incorrect.";

    public InvalidVerificationCodeException()
        : base(DefaultMessage)
    {
    }
}
