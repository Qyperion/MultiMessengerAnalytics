namespace MultiMessengerAnalytics.TestData.Scenario;

/// <summary>What a message carries besides its text.</summary>
public sealed record Attachment(AttachmentKind Kind)
{
    public long? SizeBytes { get; init; }

    /// <summary>Of a recording: a voice or video message, a video, a song, an animation.</summary>
    public TimeSpan? Length { get; init; }

    public string? FileName { get; init; }

    public string? MimeType { get; init; }

    public Sticker? Sticker { get; init; }

    public Poll? Poll { get; init; }

    /// <summary>Of a shared place.</summary>
    public (double Latitude, double Longitude)? Place { get; init; }

    /// <summary>Of a shared contact card.</summary>
    public Person? Contact { get; init; }

    /// <summary>Of a thrown die: its face and the number it shows.</summary>
    public (string Emoji, int Value)? Die { get; init; }
}

public enum AttachmentKind
{
    Photo,
    Video,

    /// <summary>A short round video recorded in the chat.</summary>
    VideoMessage,

    VoiceMessage,

    /// <summary>A song or another sound file played as music.</summary>
    Audio,

    /// <summary>A document of any other type.</summary>
    File,

    /// <summary>A short looping video without sound.</summary>
    Animation,

    Sticker,
    Location,
    Contact,
    Poll,
    Die,

    /// <summary>The preview of a link in the text.</summary>
    LinkPreview,

    /// <summary>A game, an invoice or anything else no other kind names.</summary>
    Other,
}

public sealed record Sticker(string Emoji, StickerPack Pack);

public sealed record StickerPack(long Id, string Title);

public sealed record Poll(string Question, IReadOnlyList<PollOption> Options, bool IsClosed)
{
    public int Voters => Options.Sum(option => option.Voters);
}

public sealed record PollOption(string Text, int Voters, bool IsOwnersChoice);
