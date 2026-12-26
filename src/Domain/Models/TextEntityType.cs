namespace MultiMessengerAnalytics.Domain.Models;

public enum TextEntityType
{
    Mention,

    /// <summary>Mention of a user without a username.</summary>
    MentionName,

    Url,
    TextUrl,
    Hashtag,
    BotCommand,
    Code,
    Pre,
    Spoiler,
    CustomEmoji,
    Other,
    Bold,
    Italic,
    Underline,
    Strikethrough,
    Blockquote,
}
