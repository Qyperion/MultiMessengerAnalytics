using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Signal.Reading;

using System.Collections.Frozen;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.Signal.Mapping;

internal static class SignalMedia
{
    private static readonly FrozenSet<string> Flags =
        new[] { "NONE", "VOICE_MESSAGE", "BORDERLESS", "GIF" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>What an attachment is comes from its flag, then from its content type. Signal keeps the length of a
    /// recording only for audio.</summary>
    public static DtoMedia Of(JsonElement attachment, SignalDiagnostics diagnostics)
    {
        var pointer = attachment.ObjectOf("pointer");
        var flag = attachment.EnumOf("flag");
        if (flag is not null && !Flags.Contains(flag))
            diagnostics.NoteUnknownValue("attachment.flag", flag);

        var type = flag switch
        {
            "VOICE_MESSAGE" => DtoMediaType.VoiceMsg,
            "GIF" => DtoMediaType.Gif,
            _ => TypeOf(pointer?.StringOf("contentType") ?? string.Empty),
        };

        return new DtoMedia
        {
            Type = type,
            Size = SizeOf(pointer),
            FileName = type == DtoMediaType.File ? pointer?.StringOf("fileName") : null,
            DurationSeconds = type is DtoMediaType.VoiceMsg or DtoMediaType.Audio ? pointer?.DoubleOrDigitsOf("audioDurationSeconds") ?? 0 : 0,
        };
    }

    /// <summary>Of the file as it was sent, in bytes.</summary>
    public static long SizeOf(JsonElement? pointer) =>
        pointer?.ObjectOf("locatorInfo")?.UInt64Of("size") is { } size ? (long)Math.Min(size, long.MaxValue) : 0;

    // Not MediaMimeType.Sniff, which guesses what a bare type of Telegram's hides: Signal marks a voice note and a GIF
    // by the flag and sends a sticker as a stickerMessage of its own, so here audio/ogg is an audio file, image/webp a
    // photo and image/gif a GIF.
    private static DtoMediaType TypeOf(string contentType)
    {
        if (string.Equals(contentType, "image/gif", StringComparison.OrdinalIgnoreCase))
            return DtoMediaType.Gif;

        if (contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return DtoMediaType.Photo;

        if (contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
            return DtoMediaType.Video;

        return contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) ? DtoMediaType.Audio : DtoMediaType.File;
    }
}
