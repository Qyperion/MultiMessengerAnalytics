namespace MultiMessengerAnalytics.Domain.DataAnalysis.Core;

/// <summary>The bars of a histogram of times: each bound ends one bar and starts the next, so a value on a bound goes
/// to the longer bar, and the last bar has no end. Their labels are the UI's.</summary>
public sealed class MinuteBuckets
{
    /// <summary>In minutes, ascending.</summary>
    public IReadOnlyList<int> UpperBounds { get; }

    public MinuteBuckets(params int[] upperBounds)
    {
        if (upperBounds.Length == 0 || upperBounds[0] <= 0
            || upperBounds.Zip(upperBounds.Skip(1)).Any(pair => pair.First >= pair.Second))
            throw new ArgumentException("A histogram has at least one bound, positive and ascending.", nameof(upperBounds));

        UpperBounds = [.. upperBounds];
    }
}

/// <param name="UntilMinutes">Exclusive; null on the last bar, which has no end.</param>
public sealed record MinuteBucket(int FromMinutes, int? UntilMinutes, int Count);
