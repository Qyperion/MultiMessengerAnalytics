namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

/// <summary>Mutually exclusive: a message takes the first matching member in declaration order.</summary>
public enum MessageCompositionCategory
{
    Call,

    /// <summary>Voice message or round video message.</summary>
    VoiceVideo,

    /// <summary>Every other media kind, deliberately one bucket; <c>MediaStatistics</c> splits them.</summary>
    Media,

    Forwarded,

    /// <summary>A link <see cref="LinkParser.ResolveLinks"/> finds, or a link preview.</summary>
    Link,

    EmojiOnly,

    MicroText,

    LongText,

    NormalText,

    Other,
}
