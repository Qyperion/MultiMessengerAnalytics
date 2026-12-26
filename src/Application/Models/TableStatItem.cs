using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="Magnitude">Feeds the "×" ratio; null when the row's cells are not comparable numbers.</param>
/// <param name="IsDuration">The cells are lengths of time, which give no "×" once one reads as below its unit ("&lt;1s").</param>
public record TableStatItem(
    string StatName,
    Func<UserMessagesStatistics, string> ValueFunc,
    string? Tooltip = null,
    Func<UserMessagesStatistics, double?>? Magnitude = null,
    bool IsDuration = false)
{
    public static TableStatItem Count(string name, Func<UserMessagesStatistics, long> count, string? tooltip = null) =>
        new(name, stats => NumberFormat.Integer(count(stats)), tooltip, stats => count(stats));

    /// <param name="value">Null where the side has nothing to measure it on: the cell reads <see cref="Placeholder.Missing"/>.</param>
    public static TableStatItem Measure(
        string name, Func<UserMessagesStatistics, double?> value, Func<double, string> format, string? tooltip = null) =>
        new(name, stats => value(stats) is { } measured ? format(measured) : Placeholder.Missing, tooltip, value);

    /// <param name="seconds">Null where the length is unknown: the cell reads <see cref="Placeholder.Missing"/>.</param>
    public static TableStatItem Duration(string name, Func<UserMessagesStatistics, double?> seconds, string? tooltip = null) =>
        new(name, stats => seconds(stats) is { } value ? DurationFormat.FromSeconds(value) : Placeholder.Missing, tooltip, seconds, IsDuration: true);
}
