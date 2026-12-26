using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="Length">Mean message length in characters; null for someone who wrote no text.</param>
public sealed record AverageLengthEntry(string Name, string Color, double? Length);

public static class AverageLengthComparison
{
    public const string SameLength = "Both write messages of about the same length";

    public static double Longest(IReadOnlyList<AverageLengthEntry> entries) =>
        entries.Select(entry => entry.Length ?? 0).DefaultIfEmpty().Max();

    /// <summary>Two averages are not parts of a whole, so the comparison is a ratio, never a share.</summary>
    public static string? Note(IReadOnlyList<AverageLengthEntry> entries)
    {
        if (entries is not [{ Length: > 0 and var firstLength } first, { Length: > 0 and var secondLength } second])
            return null;

        var (longer, longerLength, shorterLength) = firstLength >= secondLength
            ? (first, firstLength, secondLength)
            : (second, secondLength, firstLength);
        double ratio = longerLength / shorterLength;

        return ratio < StatisticsConstants.Takeaways.NegligibleRatio
            ? SameLength
            : $"{longer.Name} writes {NumberFormat.Times(ratio)} longer messages";
    }
}
