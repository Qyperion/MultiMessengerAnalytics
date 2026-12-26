using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Models.MessagesSearching;

public class MediaSearchOptions : BaseSearchOptions
{
    private const long BytesPerMegabyte = 1024 * 1024;

    public const double MaxMediaSizeMegabytes = 4 * 1024;

    public double? MinMediaSize { get; set; }
    public double? MaxMediaSize { get; set; }
    public IReadOnlyList<MediaType> ContainMediaTypes { get; set; } = [];

    public static IEnumerable<string> MediaTypesOf(MediaTypeSet types) =>
        Enum.GetValues<MediaType>()
            .Where(types.Contains)
            .Select(mediaType => mediaType.ToString())
            .ToList();

    public static string MediaTypeLabel(string mediaTypeName) =>
        Enum.TryParse(mediaTypeName, out MediaType mediaType) ? MediaTypeLabels.Singular(mediaType) : mediaTypeName;

    public MediaMessagesSearchOptions ToMediaMessagesSearchOptions()
    {
        var mediaMessagesSearchOptions = ToDomainOptions<MediaMessagesSearchOptions>();
        mediaMessagesSearchOptions.MinMediaSize = MegabytesToBytes(MinMediaSize);
        mediaMessagesSearchOptions.MaxMediaSize = MegabytesToBytes(MaxMediaSize);
        mediaMessagesSearchOptions.ContainMediaTypes = ContainMediaTypes;

        return mediaMessagesSearchOptions;
    }

    private static long? MegabytesToBytes(double? megabytes) =>
        megabytes is { } value ? (long)Math.Round(value * BytesPerMegabyte, MidpointRounding.ToEven) : null;
}
