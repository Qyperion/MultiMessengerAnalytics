using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Models;

public static class ParticipantRatio
{
    public const string ColumnTitle = "×";
    public const string ColumnWidth = "96px";

    public const string NotComparable = Placeholder.Missing;

    private const double SmallestShownTimes = 0.01;

    public static (UserMessagesStatistics First, UserMessagesStatistics Second)? PairFor(
        IEnumerable<TableStatItem> rows, IEnumerable<UserMessagesStatistics> users)
    {
        if (!rows.Any(row => row.Magnitude is not null))
            return null;

        var participants = users.Participants().Take(3).ToArray();
        return participants.Length == 2 ? (participants[0], participants[1]) : null;
    }

    public static string Format(TableStatItem row, UserMessagesStatistics first, UserMessagesStatistics second)
    {
        // An unnamed row is a visual separator between groups of rows; its cells stay empty.
        if (string.IsNullOrWhiteSpace(row.StatName))
            return string.Empty;

        if (row.Magnitude is not { } magnitude)
            return NotComparable;

        if (magnitude(first) is not { } numerator || magnitude(second) is not { } denominator)
            return NotComparable;

        return row.IsDuration && (IsBelowItsUnit(row.ValueFunc(first)) || IsBelowItsUnit(row.ValueFunc(second)))
            ? NotComparable
            : Of(numerator, denominator);
    }

    /// <summary>"&lt;1s" and "&lt;1m" stand for any length down to nothing, so whatever they divide would be made up.</summary>
    public static bool IsBelowItsUnit(string duration) =>
        duration is DurationFormatExtensions.UnderASecond or DurationFormatExtensions.UnderAMinute;

    /// <summary>Nothing on either side is an absence, not a tie; a zero on one side alone still divides. A tiny ratio is
    /// not a zero one: under 0.01 it reads "&lt;0.01×".</summary>
    public static string Of(double numerator, double denominator)
    {
        if (numerator == 0 && denominator == 0)
            return NotComparable;

        return numerator > 0 && denominator > 0 && numerator / denominator < SmallestShownTimes
            ? $"<{NumberFormat.Times(SmallestShownTimes)}"
            : NumberFormat.Times(numerator, denominator);
    }

    public static string Hint(UserMessagesStatistics first, UserMessagesStatistics second) =>
        Hint(GroupPresentationContext.ResolveMemberName(first), GroupPresentationContext.ResolveMemberName(second));

    public static string Hint(string firstName, string secondName) =>
        $"{firstName} ÷ {secondName}: above 1× {firstName} is higher, below 1× {secondName} is.";
}
