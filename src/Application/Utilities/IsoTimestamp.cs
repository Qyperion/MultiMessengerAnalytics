using System.Globalization;

namespace MultiMessengerAnalytics.Application.Utilities;

/// <summary>Invariant culture keeps ":" literal: a custom pattern otherwise takes the culture's separator.</summary>
public static class IsoTimestamp
{
    public static string ToMinute(DateTime time) => time.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    public static string ToSecond(DateTime time) => time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public static string ToMillisecond(DateTime time) => time.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
}
