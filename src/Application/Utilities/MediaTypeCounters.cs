using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Utilities;

public static class MediaTypeCounters
{
    /// <summary>Explicit rather than reflection over int properties, so a non-bucket counter like
    /// <see cref="MediaStatistics.AlbumsCount"/> can never leak in.</summary>
    public static IReadOnlyList<MediaType> Order { get; } =
    [
        MediaType.Photo,
        MediaType.Video,
        MediaType.Audio,
        MediaType.File,
        MediaType.WebLink,
        MediaType.Sticker,
        MediaType.Gif,
        MediaType.Poll,
        MediaType.Dice,
        MediaType.Contact,
        MediaType.Geo,
        MediaType.VoiceMsg,
        MediaType.VideoMsg,
        MediaType.SharedReel,
        MediaType.SharedPost,
        MediaType.SharedStory,
        MediaType.Other,
    ];

    /// <summary>Links counts the URLs in messages, not files.</summary>
    public static bool IsFile(MediaType type) => type != MediaType.WebLink;

    public static IReadOnlyList<MediaType> Files { get; } = [.. Order.Where(IsFile)];

    /// <summary>The rows of a source: a type it never has is no row at all, while one it has stays at zero.</summary>
    public static IEnumerable<MediaType> FilesOf(MediaTypeSet types) => Files.Where(types.Contains);
}
