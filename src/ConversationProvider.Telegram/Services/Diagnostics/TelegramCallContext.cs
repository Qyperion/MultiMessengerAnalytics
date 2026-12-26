using System.Collections.Concurrent;
using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;

/// <summary>WTelegramClient logs an absorbed FLOOD_WAIT without the method, so it goes to what is in flight.</summary>
public static class TelegramCallContext
{
    private static readonly ConcurrentDictionary<string, int> InFlight = new();

    public static void Enter(string operation)
    {
        if (!string.IsNullOrEmpty(operation))
            InFlight.AddOrUpdate(operation, 1, (_, count) => count + 1);
    }

    public static void Exit(string operation)
    {
        if (!string.IsNullOrEmpty(operation))
            InFlight.AddOrUpdate(operation, 0, (_, count) => Math.Max(0, count - 1));
    }

    public static string? DescribeInFlight()
    {
        var active = InFlight
            .Where(pair => pair.Value > 0)
            .OrderByDescending(pair => pair.Value)
            .Select(pair => pair.Value > 1 ? string.Create(CultureInfo.InvariantCulture, $"{pair.Key}×{pair.Value}") : pair.Key)
            .ToList();

        return active.Count == 0 ? null : string.Join(", ", active);
    }
}
