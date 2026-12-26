namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>Two median conventions are deliberately kept: message lengths average the two central values, word
/// lengths take the upper one.</summary>
internal static class HistogramStatistics
{
    /// <summary>Ties keep the first bin in enumeration order: pass a deterministically built histogram.</summary>
    public static int Mode(IReadOnlyDictionary<int, int> histogram)
    {
        int mode = 0;
        int maxCount = -1;
        foreach (var (value, count) in histogram)
        {
            if (count > maxCount)
            {
                maxCount = count;
                mode = value;
            }
        }
        return mode;
    }

    public static double Median(IReadOnlyDictionary<int, int> histogram, int total)
    {
        int lowerIndex = (total - 1) / 2;
        int upperIndex = total / 2;
        int lowerValue = 0;
        int upperValue = 0;
        bool lowerFound = false;
        int cumulative = 0;

        foreach (var (value, count) in histogram.OrderBy(entry => entry.Key))
        {
            cumulative += count;
            if (!lowerFound && cumulative > lowerIndex)
            {
                lowerValue = value;
                lowerFound = true;
            }
            if (cumulative > upperIndex)
            {
                upperValue = value;
                break;
            }
        }

        return (lowerValue + upperValue) / 2.0;
    }

    public static int UpperMedian(IReadOnlyDictionary<int, int> histogram, int total)
    {
        int medianIndex = total / 2;
        int cumulative = 0;
        foreach (var (value, count) in histogram.OrderBy(entry => entry.Key))
        {
            cumulative += count;
            if (cumulative > medianIndex)
                return value;
        }
        return 0;
    }
}
