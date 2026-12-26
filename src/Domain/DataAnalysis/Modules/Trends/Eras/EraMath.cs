using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;

internal static class EraMath
{
    /// <summary>Scales a median absolute deviation to the standard deviation of a normal sample.</summary>
    public const double MadToSigma = 1.4826;

    public static double Quantile(IReadOnlyCollection<double> values, double quantile)
    {
        if (values.Count == 0)
            return 0;

        var sorted = values.Order().ToArray();
        double position = quantile * (sorted.Length - 1);
        int lower = (int)Math.Floor(position);
        int upper = Math.Min(sorted.Length - 1, lower + 1);
        return sorted[lower] + (sorted[upper] - sorted[lower]) * (position - lower);
    }

    public static double MedianAbsoluteDeviation(IReadOnlyCollection<double> values, double median) =>
        values.Median(value => Math.Abs(value - median));
}
