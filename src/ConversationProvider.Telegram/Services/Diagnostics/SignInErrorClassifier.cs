using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram;

using TL;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;

/// <summary>WTelegramClient (≤ 4.4.x) has no typed sign-in errors; they are matched by Telegram name.</summary>
public static class SignInErrorClassifier
{
    public static SignInRejectedException? Classify(RpcException exception)
    {
        var error = exception.Message;

        if (Names(error, "PHONE_NUMBER_INVALID") || Names(error, "PHONE_NUMBER_UNOCCUPIED"))
            return new SignInRejectedException(SignInRejection.InvalidPhone, exception);

        if (Names(error, "PHONE_NUMBER_BANNED"))
            return new SignInRejectedException(SignInRejection.BannedPhone, exception);

        if (Names(error, "API_ID_INVALID") || Names(error, "API_ID_PUBLISHED_FLOOD"))
            return new SignInRejectedException(SignInRejection.InvalidApiCredentials, exception);

        if (Names(error, "PHONE_CODE_EXPIRED"))
            return new SignInRejectedException(SignInRejection.CodeExpired, exception);

        if (TelegramErrorClassifier.FloodWaitSecondsOrNull(exception) is { } seconds)
            return new SignInRejectedException(SignInRejection.TooManyAttempts, exception) { RetryAfter = TimeSpan.FromSeconds(seconds) };

        if (Names(error, "PHONE_NUMBER_FLOOD") || Names(error, "PHONE_PASSWORD_FLOOD") || TelegramErrorClassifier.IsFloodWait(exception))
            return new SignInRejectedException(SignInRejection.TooManyAttempts, exception);

        return null;
    }

    public static SignInRejectedException UnsupportedStep(string? loginStep) => new(SignInRejection.UnsupportedStep)
    {
        Step = loginStep switch
        {
            WTelegramLoginStep.Name => "new account sign-up",
            WTelegramLoginStep.Email => "email address",
            WTelegramLoginStep.EmailVerificationCode => "email code",
            _ => loginStep,
        },
    };

    private static bool Names(string error, string telegramError) => error.Contains(telegramError, StringComparison.Ordinal);
}
