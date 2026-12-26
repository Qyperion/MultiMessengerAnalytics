namespace MultiMessengerAnalytics.Domain.Utilities.Extensions;

public static class StatisticsExtensions
{
    extension<TSource>(IEnumerable<TSource> source)
    {
        /// <summary>Zero for an empty source.</summary>
        public double Median(Func<TSource, int> selector) =>
            MedianOfDoubles(source.Select(item => (double)selector(item)));

        public double Median(Func<TSource, double> selector) =>
            MedianOfDoubles(source.Select(selector));

        public TimeSpan Median(Func<TSource, TimeSpan> selector)
        {
            var ticks = source.Select(item => selector(item).Ticks).Order().ToArray();
            if (ticks.Length == 0)
                return default;

            int mid = ticks.Length / 2;
            long medianTicks = (ticks.Length & 1) == 1
                ? ticks[mid]
                : (ticks[mid - 1] + ticks[mid]) / 2;
            return TimeSpan.FromTicks(medianTicks);
        }
    }

    private static double MedianOfDoubles(IEnumerable<double> values)
    {
        var sorted = values.Order().ToArray();
        if (sorted.Length == 0)
            return default;

        int mid = sorted.Length / 2;
        return (sorted.Length & 1) == 1
            ? sorted[mid]
            : (sorted[mid - 1] + sorted[mid]) / 2.0;
    }
}
