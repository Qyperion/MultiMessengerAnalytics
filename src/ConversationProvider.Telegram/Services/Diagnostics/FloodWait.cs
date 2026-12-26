using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;

public static class FloodWait
{
    public const string Prefix = "FLOOD_WAIT";
    public const string Token = Prefix + "_";

    public static string Format(int seconds) => Token + seconds.ToString(CultureInfo.InvariantCulture);

    public static bool IsMentionedIn(string? message) =>
        message?.Contains(Prefix, StringComparison.OrdinalIgnoreCase) == true;

    public static int? ParseSeconds(string? message)
    {
        if (string.IsNullOrEmpty(message))
            return null;

        var index = message.IndexOf(Token, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
            return null;

        var tail = message.AsSpan(index + Token.Length);
        var end = 0;
        while (end < tail.Length && char.IsDigit(tail[end]))
            end++;

        return end > 0 && int.TryParse(tail[..end], CultureInfo.InvariantCulture, out var seconds) ? seconds : null;
    }

    /// <param name="statedSeconds">A wait the exception keeps in a field while its message holds a placeholder.</param>
    public static int? SecondsIn(Exception exception, Func<Exception, int?> statedSeconds)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (!IsMentionedIn(current.Message))
                continue;

            var stated = statedSeconds(current);
            var seconds = stated is > 0 ? stated : ParseSeconds(current.Message);
            if (seconds is > 0)
                return seconds;
        }

        return null;
    }
}
