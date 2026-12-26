using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;

using TL;

using WTelegram;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;

public static class TelegramErrorClassifier
{
    private const int MaxDetailLength = 500;

    private const int FirstServerErrorCode = 500;

    // Not a method's answer: Telegram closes the connection with it.
    private const int TooManyConnectionsCode = 429;

    private const int KeyForgottenCode = 404;

    public static (ApiCallStatus Status, string? Detail) Classify(Exception exception)
    {
        if (exception is OperationCanceledException)
            return (ApiCallStatus.Canceled, null);

        if (FloodWaitSecondsOrNull(exception) is { } floodSeconds)
            return (ApiCallStatus.FloodWait, FloodWait.Format(floodSeconds));

        return (ApiCallStatus.Error, BuildErrorDetail(exception));
    }

    // RpcException's Message is the literal "FLOOD_WAIT_X" placeholder; the real wait is in its X field.
    public static int? FloodWaitSecondsOrNull(Exception exception) =>
        FloodWait.SecondsIn(exception, current =>
            current is RpcException { X: > 0 } rpc && rpc.Message?.Contains(FloodWait.Token, StringComparison.OrdinalIgnoreCase) == true
                ? rpc.X
                : null);

    // Broader than the FLOOD_WAIT_n form on purpose: a bare FLOOD_WAIT still means "back off".
    public static bool IsFloodWait(Exception exception) => FloodWait.IsMentionedIn(exception.Message);

    public static int FloodWaitDelaySeconds(Exception exception)
        => exception is RpcException { X: > 0 } rpc ? rpc.X : 1;

    // WTelegramClient (≤ 4.4.x) surfaces these as message tokens, not typed exceptions.
    public static bool IsAuthRevoked(Exception exception)
    {
        var message = exception.Message;
        if (string.IsNullOrEmpty(message))
            return false;

        return message.Contains("AUTH_KEY_UNREGISTERED", StringComparison.OrdinalIgnoreCase)
            || message.Contains("AUTH_KEY_INVALID", StringComparison.OrdinalIgnoreCase)
            || message.Contains("AUTH_KEY_DUPLICATED", StringComparison.OrdinalIgnoreCase)
            || message.Contains("SESSION_REVOKED", StringComparison.OrdinalIgnoreCase)
            || message.Contains("SESSION_EXPIRED", StringComparison.OrdinalIgnoreCase)
            || message.Contains("USER_DEACTIVATED", StringComparison.OrdinalIgnoreCase);
    }

    // The transport's answer, worded by the client library: the data centre no longer has the key of this connection.
    private static bool IsKeyForgotten(Exception exception) =>
        exception is RpcException { Code: KeyForgottenCode } && exception.Message.Contains("Auth key not found", StringComparison.OrdinalIgnoreCase);

    /// <summary>Trouble on Telegram's side, which says nothing of what was asked for; a time-out there is a negative
    /// code.</summary>
    public static bool IsServerTrouble(RpcException answer) => answer.Code is >= FirstServerErrorCode or < 0 or TooManyConnectionsCode;

    /// <summary>What a failed data call means to code that knows nothing of Telegram. A cancellation is taken for the
    /// client's, which cancels what it was sending over a connection it lost: one the caller asked for is not for here.</summary>
    /// <param name="isOfAFile">A file may lie at another data centre, which knows the account by a key of its own: one
    /// forgotten there ends no session.</param>
    /// <returns>Null for a failure that is neither the session's end, throttling nor worth another try: it goes on as it
    /// is.</returns>
    public static Exception? AsProviderFailure(Exception exception, string messengerName, bool isOfAFile = false)
    {
        if (exception is OperationCanceledException || ConnectivityFault.IsTransient(exception))
            return new TransientProviderException(exception);

        if (IsAuthRevoked(exception) || (!isOfAFile && IsKeyForgotten(exception)))
            return new ProviderSessionEndedException(messengerName, exception);

        var isFloodWait = IsFloodWait(exception);

        // An answer from Telegram stands as given unless the trouble is its own; the client's own fault is the connection's.
        var isClientFault = exception.GetType() == typeof(WTException);

        if ((isFloodWait || isClientFault) && FloodWaitSecondsOrNull(exception) is { } seconds)
            return new ProviderThrottledException(messengerName, TimeSpan.FromSeconds(seconds), exception);

        if (isFloodWait)
            return new ProviderThrottledException(messengerName, retryAfter: null, exception);

        return isClientFault || exception is RpcException answer && IsServerTrouble(answer) ? new TransientProviderException(exception) : null;
    }

    private static string BuildErrorDetail(Exception exception)
    {
        var detail = $"{exception.GetType().Name}: {exception.Message}";
        return detail.Length <= MaxDetailLength ? detail : detail[..MaxDetailLength];
    }
}
