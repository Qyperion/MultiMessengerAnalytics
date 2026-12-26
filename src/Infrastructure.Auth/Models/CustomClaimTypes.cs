namespace MultiMessengerAnalytics.Infrastructure.Auth.Models;

public static class CustomClaimTypes
{
    public const string Timezone = nameof(Timezone);

    /// <summary>The zones of the days spent outside <see cref="Timezone"/>; absent without any.</summary>
    public const string ZonePeriods = nameof(ZonePeriods);

    public const string DecryptionKey = nameof(DecryptionKey);
    public const string DataProvider = nameof(DataProvider);
    public const string UserSettings = nameof(UserSettings);
    public const string StatisticsSettings = nameof(StatisticsSettings);
    public const string RegionalFormat = nameof(RegionalFormat);

    /// <summary>Mirrored on the session record, so they outlive any one JWT.</summary>
    public static IReadOnlyList<string> Preferences { get; } = [UserSettings, StatisticsSettings, RegionalFormat, Timezone, ZonePeriods];
}
