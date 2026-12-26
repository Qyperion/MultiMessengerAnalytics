using MultiMessengerAnalytics.ConversationProvider.Diagnostics;

using Serilog;
using Serilog.Events;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;

/// <summary>A flood WTelegramClient waits out itself never throws, so its log is that flood's only trace; a longer one
/// is thrown, and the call it ends records it. While a session resumes no call is recorded, so there the log is the only
/// trace of any flood. First recorder wins.</summary>
public static class FloodWaitLogTap
{
    private const string UnattributedOperation = "(flood wait)";

    private static readonly Lock Gate = new();
    private static bool _installed;

    /// <param name="retryThresholdSeconds">The longest flood the client waits out itself, its <c>FloodRetryThreshold</c>.</param>
    public static void EnsureInstalled(IApiCallRecorder recorder, int retryThresholdSeconds)
    {
        if (recorder is null)
            return;

        lock (Gate)
        {
            if (_installed)
                return;

            WTelegram.Helpers.Log = (level, message) =>
                Handle(recorder, retryThresholdSeconds, TelegramCallContext.DescribeInFlight, level, message);
            _installed = true;
        }
    }

    internal static void Handle(
        IApiCallRecorder recorder, int retryThresholdSeconds, Func<string?> describeCallsInFlight, int level, string message)
    {
        if (FloodWait.ParseSeconds(message) is { } floodSeconds && floodSeconds > 0)
        {
            try
            {
                var callsInFlight = describeCallsInFlight();
                if (floodSeconds <= retryThresholdSeconds || callsInFlight is null)
                    recorder.Record(FloodWaitRecord(floodSeconds, callsInFlight ?? ExtractMethod(message)));
            }
            catch
            {
                // Diagnostics must never disrupt the live Telegram call path.
            }
        }

        Log.Write(ResolveLevel(level, message), "WTelegram: {WTelegramMessage}", message);
    }

    private static ApiCallRecord FloodWaitRecord(int seconds, string? operation) => new()
    {
        TimestampUtc = DateTime.UtcNow,
        Provider = TelegramConversationProviderInfo.Name,
        Operation = string.IsNullOrEmpty(operation) ? UnattributedOperation : operation,
        DurationMs = seconds * 1000L,
        Status = ApiCallStatus.FloodWait,
        Detail = FloodWait.Format(seconds),
    };

    internal static LogEventLevel ResolveLevel(int wtelegramLevel, string message)
    {
        // 420 FLOOD_WAIT and 303 *_MIGRATE are routine, high-volume control responses WTelegramClient resolves itself.
        if (IsRoutineControlResponse(message))
            return LogEventLevel.Debug;

        // WTelegram logs the 2FA prompt, code sending and salt rotation at Warning/Error, but they are expected.
        if (IsExpectedNotice(message))
            return LogEventLevel.Information;

        return ToSerilogLevel(wtelegramLevel);
    }

    private static bool IsRoutineControlResponse(string message)
        => FloodWait.IsMentionedIn(message) || Mentions(message, "_MIGRATE");

    private static bool IsExpectedNotice(string message)
        => Mentions(message, "SESSION_PASSWORD_NEEDED")
            || Mentions(message, "verification code")
            || Mentions(message, "2FA")
            || Mentions(message, "password is needed")
            || Mentions(message, "Server salt has changed");

    private static bool Mentions(string message, string token)
        => !string.IsNullOrEmpty(message) && message.Contains(token, StringComparison.OrdinalIgnoreCase);

    private static LogEventLevel ToSerilogLevel(int level) => level switch
    {
        <= 0 => LogEventLevel.Verbose,
        1 => LogEventLevel.Debug,
        // WTelegram's Information tier is connection-lifecycle chatter.
        2 => LogEventLevel.Debug,
        3 => LogEventLevel.Warning,
        _ => LogEventLevel.Error,
    };

    private static string? ExtractMethod(string message)
    {
        if (string.IsNullOrEmpty(message))
            return null;

        // WTelegram flood lines often name the throttled method, e.g. "... messages.GetHistory (FLOOD_WAIT_17)".
        foreach (var token in message.Split([' ', '(', ')', ':', ','], StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Contains('.') && token.Length is > 3 and < 64
                && !token.Contains("FLOOD", StringComparison.OrdinalIgnoreCase))
                return token;
        }

        return null;
    }
}
