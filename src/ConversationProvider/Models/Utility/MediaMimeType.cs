namespace MultiMessengerAnalytics.ConversationProvider.Models.Utility;

public static class MediaMimeType
{
    /// <summary>For a file that carries no media attributes; an animated sticker, a GIF or a voice note cannot be told
    /// by its mime type alone.</summary>
    public static DtoMediaType Sniff(string? mimeType)
    {
        var mediaType = mimeType.AsSpan();
        var parameterStart = mediaType.IndexOf(';');
        if (parameterStart >= 0)
            mediaType = mediaType[..parameterStart];
        mediaType = mediaType.Trim();

        if (mediaType.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
            return DtoMediaType.Video;

        if (mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return mediaType.Equals("image/webp", StringComparison.OrdinalIgnoreCase) ? DtoMediaType.Sticker : DtoMediaType.Photo;

        if (mediaType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
            return mediaType.Equals("audio/ogg", StringComparison.OrdinalIgnoreCase) ? DtoMediaType.VoiceMsg : DtoMediaType.Audio;

        return DtoMediaType.File;
    }
}
