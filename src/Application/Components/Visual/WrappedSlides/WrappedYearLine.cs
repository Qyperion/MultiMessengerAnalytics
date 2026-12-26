namespace MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;

/// <param name="Months">January first; null for a month the data does not reach, where the line has no point.</param>
public sealed record WrappedYearLine(string Name, string Color, IReadOnlyList<int?> Months)
{
    /// <param name="coveredFrom">The first day of the data, when it begins partway through the year.</param>
    /// <param name="coveredTo">The last day of the data, when it ends in the year.</param>
    public static WrappedYearLine Of(string name, string color, IReadOnlyList<int> months, DateTime? coveredFrom, DateTime? coveredTo) =>
        new(name, color, [.. months.Select((count, index) => index + 1 < coveredFrom?.Month || index + 1 > coveredTo?.Month ? (int?)null : count)]);
}
