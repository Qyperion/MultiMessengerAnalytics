namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>Every bar, an empty one too, so a chart keeps the same columns.</summary>
internal static class MinuteHistogram
{
    public static MinuteBucket[] Count(IEnumerable<double> minutes, MinuteBuckets buckets)
    {
        var bounds = buckets.UpperBounds;
        var counts = new int[bounds.Count + 1];
        foreach (var value in minutes)
            counts[BucketIndex.OfMinutes(value, buckets)]++;

        var result = new MinuteBucket[counts.Length];
        for (int i = 0; i < counts.Length; i++)
            result[i] = new MinuteBucket(i == 0 ? 0 : bounds[i - 1], i < bounds.Count ? bounds[i] : null, counts[i]);
        return result;
    }
}
