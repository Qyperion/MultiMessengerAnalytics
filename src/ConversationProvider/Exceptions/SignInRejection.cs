namespace MultiMessengerAnalytics.ConversationProvider.Exceptions;

public enum SignInRejection
{
    InvalidPhone,
    BannedPhone,
    TooManyAttempts,
    CodeExpired,
    UnsupportedStep,
    InvalidApiCredentials,
}
