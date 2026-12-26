using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

using System.Collections.Frozen;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>Reflection keeps the hash complete by construction: a new knob invalidates existing summaries.</summary>
public static class StatisticsSettingsHash
{
    private static readonly FrozenSet<string> LeftOut = FrozenSet.Create(
        StringComparer.Ordinal,

        // What the source tells is no knob: a session's summaries are all built under the same one.
        nameof(StatisticsConfiguration.KnownData),
        nameof(StatisticsConfiguration.MediaTypes),

        // A channel's posts alone read these, and a channel has no summary.
        nameof(StatisticsConfiguration.TopPostsCount),
        nameof(StatisticsConfiguration.ErrWindowPosts),
        nameof(StatisticsConfiguration.MinViewsForRateMetrics),

        // A chat's page alone shows what these change: no figure of a summary reads them.
        nameof(StatisticsConfiguration.MonologueMinLength),
        nameof(StatisticsConfiguration.RapidFireMaxIntraBurstGap),
        nameof(StatisticsConfiguration.RapidFireMinBurstSize),
        nameof(StatisticsConfiguration.RapidFireMaxMedianWordsPerMessage));

    public static string Compute(StatisticsConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var parts = configuration.GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => !LeftOut.Contains(property.Name))
            .OrderBy(property => property.Name, StringComparer.Ordinal)
            .Select(property => $"{property.Name}={FormatValue(property.GetValue(configuration))}");

        var canonical = string.Join(';', parts);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(hash, 0, 8);
    }

    private static string FormatValue(object? value) => value switch
    {
        // Ticks: exact and culture-independent.
        TimeSpan timeSpan => timeSpan.Ticks.ToString(CultureInfo.InvariantCulture),
        DayBoundary dayBoundary => dayBoundary.StartHour.ToString(CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value?.ToString() ?? string.Empty,
    };
}
