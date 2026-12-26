using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>Which bucket of a histogram a value falls into: the one rule its counts and a single value marked on it
/// (a median) share.</summary>
public static class BucketIndex
{
    public static int OfMinutes(double minutes, MinuteBuckets buckets)
    {
        var bounds = buckets.UpperBounds;
        for (int index = 0; index < bounds.Count; index++)
            if (minutes < bounds[index])
                return index;

        return bounds.Count;
    }

    /// <summary>Among <see cref="StatisticsConstants.Sessions.LengthBuckets"/>.</summary>
    public static int? OfSessionLength(double messages)
    {
        var buckets = StatisticsConstants.Sessions.LengthBuckets;
        for (int index = 0; index < buckets.Length; index++)
            if (messages <= buckets[index].MaxCount)
                return index;

        return null;
    }

    /// <summary>Null outside the bands, which start at the lowest one that holds a post.</summary>
    public static int? OfViews(double views, IReadOnlyList<ViewsDistributionBucket> bands)
    {
        for (int index = 0; index < bands.Count; index++)
            if (views >= bands[index].LowerBound && views < bands[index].UpperBoundExclusive)
                return index;

        return null;
    }
}
