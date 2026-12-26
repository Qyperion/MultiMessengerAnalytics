using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Utility;

[ProtoContract(SkipConstructor = true)]
public record DtoMedia
{
    [ProtoMember(1)] public DtoMediaType Type { get; set; }
    [ProtoMember(2)] public long Size { get; set; }
    [ProtoMember(3)] public string? FileName { get; set; }
    [ProtoMember(4)] public string? Url { get; set; }

    /// <summary>0 = unknown or non-timed media.</summary>
    [ProtoMember(5)] public double DurationSeconds { get; set; }

    [ProtoMember(6)] public string? StickerAltEmoji { get; set; }
    [ProtoMember(7)] public string? DiceEmoji { get; set; }
    [ProtoMember(8)] public int DiceValue { get; set; }

    /// <summary>The username of whoever posted what a share sends on.</summary>
    [ProtoMember(9)] public string? ContentOwner { get; set; }

    /// <summary>The sticker's document id.</summary>
    [ProtoMember(10)] public long? StickerId { get; set; }

    /// <summary>With <see cref="StickerSetAccessHash"/>, enough to ask for the sticker's pack.</summary>
    [ProtoMember(11)] public long? StickerSetId { get; set; }

    [ProtoMember(12)] public long? StickerSetAccessHash { get; set; }

    [ProtoMember(13)] public DtoPoll? Poll { get; set; }
}
