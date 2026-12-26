using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;

/// <summary>Messages by the type of their media. A link preview is counted nowhere: links are counted in the text, not
/// as files.</summary>
public sealed class MediaCounts
{
    private static readonly MediaType[] CountedTypes = [.. Enum.GetValues<MediaType>().Where(IsCounted)];

    private static readonly int Slots = (int)Enum.GetValues<MediaType>().Max() + 1;

    private readonly int[] _counts;

    public static MediaCounts None { get; } = new(new int[Slots]);

    private MediaCounts(int[] counts) => _counts = counts;

    /// <exception cref="ArgumentOutOfRangeException">For a type counted nowhere.</exception>
    public int this[MediaType type] => IsCounted(type)
        ? _counts[(int)type]
        : throw new ArgumentOutOfRangeException(nameof(type), type, null);

    public int Total => _counts.Sum();

    /// <summary>In the order of <see cref="MediaType"/>; a type with no message is left out.</summary>
    public IReadOnlyDictionary<MediaType, int> ByType =>
        CountedTypes.Where(type => _counts[(int)type] > 0).ToDictionary(type => type, type => _counts[(int)type]);

    public static bool IsCounted(MediaType type) =>
        type is not (MediaType.None or MediaType.WebLink) && Enum.IsDefined(type);

    public static MediaCounts Count(IEnumerable<MediaType> types)
    {
        var counts = new int[Slots];
        foreach (var type in types)
        {
            if (IsCounted(type))
                counts[(int)type]++;
        }
        return new MediaCounts(counts);
    }

    /// <summary>A type counted nowhere is dropped.</summary>
    public static MediaCounts Of(IReadOnlyDictionary<MediaType, int>? countsByType)
    {
        var counts = new int[Slots];
        foreach (var (type, count) in countsByType ?? new Dictionary<MediaType, int>())
        {
            if (IsCounted(type))
                counts[(int)type] = count;
        }
        return new MediaCounts(counts);
    }

    public static MediaCounts operator +(MediaCounts left, MediaCounts right)
    {
        var counts = new int[Slots];
        for (int slot = 0; slot < Slots; slot++)
            counts[slot] = left._counts[slot] + right._counts[slot];
        return new MediaCounts(counts);
    }

    public static MediaCounts Sum(IEnumerable<MediaCounts> counts) => counts.Aggregate(None, (total, next) => total + next);
}
