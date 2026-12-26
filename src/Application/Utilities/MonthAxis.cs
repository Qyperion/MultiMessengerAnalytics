namespace MultiMessengerAnalytics.Application.Utilities;

public static class MonthAxis
{
    /// <summary>
    /// A month without a point pairs with null, so a chart spaces time evenly. <paramref name="points"/> must be in
    /// month order.
    /// </summary>
    /// <param name="through">A moment the axis runs on to past the last point, such as the history's last message.</param>
    public static IReadOnlyList<(DateTime Month, T? Point)> Fill<T>(
        IReadOnlyList<T> points, Func<T, (int Year, int Month)> monthOf, DateTime? through = null)
        where T : class
    {
        if (points.Count == 0)
            return [];

        var byMonth = points.ToDictionary(point => StartOf(monthOf(point)));
        var last = StartOf(monthOf(points[^1]));
        if (through is { } end && StartOf((end.Year, end.Month)) > last)
            last = StartOf((end.Year, end.Month));
        var filled = new List<(DateTime, T?)>();
        for (var month = StartOf(monthOf(points[0])); month <= last; month = month.AddMonths(1))
            filled.Add((month, byMonth.GetValueOrDefault(month)));
        return filled;
    }

    /// <summary>Cuts a dense month series to the axis <see cref="Fill"/> lays over its months with data.</summary>
    public static IReadOnlyList<(DateTime Month, T? Point)> Trim<T>(
        IReadOnlyList<T> months, Func<T, DateTime> monthStartOf, Func<T, bool> hasData)
        where T : class
    {
        int first = -1;
        int last = -1;
        for (int i = 0; i < months.Count; i++)
        {
            if (!hasData(months[i]))
                continue;

            if (first < 0)
                first = i;
            last = i;
        }

        if (first < 0)
            return [];

        var trimmed = new List<(DateTime, T?)>(last - first + 1);
        for (int i = first; i <= last; i++)
            trimmed.Add((monthStartOf(months[i]), hasData(months[i]) ? months[i] : null));
        return trimmed;
    }

    private static DateTime StartOf((int Year, int Month) month) => new(month.Year, month.Month, 1);
}
