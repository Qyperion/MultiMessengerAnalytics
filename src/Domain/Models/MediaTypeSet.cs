namespace MultiMessengerAnalytics.Domain.Models;

/// <summary>The media types a source has at all. A type outside the set is shown nowhere; one inside it stays even at
/// zero.</summary>
public readonly record struct MediaTypeSet
{
    private readonly int _bits;

    private MediaTypeSet(int bits) => _bits = bits;

    /// <summary>What messengers attach to a message themselves, as opposed to posts passed on from a feed.</summary>
    public static MediaTypeSet Attachments { get; } = Of(
    [
        MediaType.Photo,
        MediaType.Video,
        MediaType.Audio,
        MediaType.Sticker,
        MediaType.File,
        MediaType.WebLink,
        MediaType.Geo,
        MediaType.VoiceMsg,
        MediaType.VideoMsg,
        MediaType.Other,
        MediaType.Gif,
        MediaType.Poll,
        MediaType.Dice,
        MediaType.Contact,
    ]);

    public static MediaTypeSet Of(IEnumerable<MediaType> types) =>
        new(types.Aggregate(0, (bits, type) => bits | BitOf(type)));

    public bool Contains(MediaType type) => (_bits & BitOf(type)) != 0;

    private static int BitOf(MediaType type) => 1 << (int)type;
}
