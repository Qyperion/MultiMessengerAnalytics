using System.Globalization;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

/// <summary>Both ends inclusive.</summary>
public readonly record struct MessageLengthRange(int From, int To)
{
    public string Label => From == To
        ? From.ToString(CultureInfo.InvariantCulture)
        : string.Create(CultureInfo.InvariantCulture, $"{From}–{To}");
}

public static class MessageLengthBuckets
{
    public const int MaxBucketCount = 25;

    /// <summary>
    /// Cuts 1..max at the message quantiles, so the thin tail folds into one range; a length passing several quantiles
    /// closes a single range. A range closes at a quantile only once it is at least as wide as the one before it, so the
    /// widths never fall as the lengths grow: a range of one length between two of two would stand half as high as its
    /// neighbors for its width alone. With fewer messages than ranges the ranges are equally wide instead.
    /// </summary>
    /// <param name="messagesByLength">Index = message length in chars.</param>
    public static IReadOnlyList<MessageLengthRange> EqualFrequencyRanges(IReadOnlyList<int> messagesByLength)
    {
        ArgumentNullException.ThrowIfNull(messagesByLength);

        int maxLength = 0;
        int messagesCount = 0;
        for (int length = 0; length < messagesByLength.Count; length++)
        {
            if (messagesByLength[length] <= 0)
                continue;

            maxLength = length;
            messagesCount += messagesByLength[length];
        }

        if (maxLength == 0)
            return [];

        if (messagesCount < MaxBucketCount)
            return EqualWidthRanges(maxLength);

        var ranges = new List<MessageLengthRange>();

        int rangeStart = 1;
        long messagesUpToLength = 0;
        int quantilesPassed = 0;
        int previousWidth = 0;
        for (int length = rangeStart; length <= maxLength; length++)
        {
            messagesUpToLength += messagesByLength[length];
            int quantilesReached = (int)(messagesUpToLength * MaxBucketCount / messagesCount);
            int width = length - rangeStart + 1;

            if (quantilesReached > quantilesPassed && quantilesPassed < MaxBucketCount - 1 && width >= previousWidth)
            {
                ranges.Add(new MessageLengthRange(rangeStart, length));
                rangeStart = length + 1;
                quantilesPassed = quantilesReached;
                previousWidth = width;
            }
        }

        if (rangeStart <= maxLength && maxLength - rangeStart + 1 >= previousWidth)
            ranges.Add(new MessageLengthRange(rangeStart, maxLength));
        else if (ranges.Count > 0)
            ranges[^1] = ranges[^1] with { To = maxLength };

        return ranges;
    }

    private static List<MessageLengthRange> EqualWidthRanges(int maxLength)
    {
        int width = Math.Max(1, (int)Math.Ceiling(maxLength / (double)MaxBucketCount));
        var ranges = new List<MessageLengthRange>();
        for (int start = 1; start <= maxLength; start += width)
            ranges.Add(new MessageLengthRange(start, Math.Min(start + width - 1, maxLength)));
        return ranges;
    }
}
