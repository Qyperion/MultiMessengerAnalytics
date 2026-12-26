using MultiMessengerAnalytics.TestData.Scenario;

namespace MultiMessengerAnalytics.TestData.Generation;

/// <summary>How often a chat's messages carry each feature, as a chance per message.</summary>
internal sealed record Habits
{
    public static IReadOnlyList<(AttachmentKind Kind, double Weight)> EverydayAttachments { get; } =
    [
        (AttachmentKind.Photo, 40), (AttachmentKind.Sticker, 18), (AttachmentKind.Animation, 8), (AttachmentKind.VoiceMessage, 10),
        (AttachmentKind.Video, 6), (AttachmentKind.VideoMessage, 4), (AttachmentKind.File, 5), (AttachmentKind.Audio, 3),
        (AttachmentKind.Location, 2), (AttachmentKind.Contact, 1), (AttachmentKind.Die, 1), (AttachmentKind.Other, 1),
    ];

    public static Habits Rich { get; } = new()
    {
        Replies = 0.10,
        Reactions = 0.12,
        Edits = 0.03,
        Forwards = 0.015,
        Links = 0.02,
        Hashtags = 0.01,
        Attachments = 0.08,
        Albums = 0.2,
    };

    public static Habits Plain { get; } = new() { Replies = 0.04, Reactions = 0.05, Edits = 0.02, Links = 0.01, Attachments = 0.05 };

    public static Habits Group { get; } = new()
    {
        Replies = 0.15,
        Reactions = 0.18,
        Edits = 0.03,
        Forwards = 0.02,
        Links = 0.03,
        Hashtags = 0.02,
        Mentions = 0.04,
        Attachments = 0.08,
        InlineBot = 0.3,
        Albums = 0.15,
    };

    public double Replies { get; init; }
    public double Reactions { get; init; }
    public double Edits { get; init; }
    public double Forwards { get; init; }
    public double Links { get; init; }
    public double Hashtags { get; init; }
    public double Mentions { get; init; }
    public double Attachments { get; init; }
    public IReadOnlyList<(AttachmentKind Kind, double Weight)> AttachmentKinds { get; init; } = EverydayAttachments;

    /// <summary>Of the animations, how many are sent through an inline bot.</summary>
    public double InlineBot { get; init; }

    /// <summary>Of the photos, how many start an album of a few sent together.</summary>
    public double Albums { get; init; }

    /// <summary>Of the messages with an attachment, how many carry words too.</summary>
    public double Captions { get; init; } = 0.2;
}
