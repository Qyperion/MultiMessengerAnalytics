using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Base;

public enum DtoTextEntityType
{
    Mention,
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

[ProtoContract(SkipConstructor = true)]
public class DtoTextEntity
{
    [ProtoMember(1)] public DtoTextEntityType Type { get; set; }

    /// <summary>In UTF-16 code units into <see cref="DtoMessage.Text"/>.</summary>
    [ProtoMember(2)] public int Offset { get; set; }
    [ProtoMember(3)] public int Length { get; set; }

    /// <summary>Set for a <see cref="DtoTextEntityType.TextUrl"/> entity; empty otherwise.</summary>
    [ProtoMember(4)] public string Url { get; set; } = string.Empty;

    /// <summary>Carried by <see cref="DtoTextEntityType.MentionName"/>; empty otherwise.</summary>
    [ProtoMember(5)] public string UserId { get; set; } = string.Empty;
}
