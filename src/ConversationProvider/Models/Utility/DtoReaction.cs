using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Utility;

[ProtoContract(SkipConstructor = true)]
public class DtoReaction
{
    /// <summary>A paid reaction has no emoji of its own: the providers write the plain star, which the analysis cannot
    /// tell apart from it.</summary>
    public const string PaidStarEmoji = "⭐";

    public const string UnknownEmoji = "❓";

    /// <summary>Of a custom emoji the source does not tell from another.</summary>
    public const string UnknownCustomEmoji = "0";

    /// <summary>Of a custom emoji, digits alone, an id: a stored summary keeps no <see cref="IsCustomEmoji"/> and tells one
    /// by them.</summary>
    [ProtoMember(1)] public string Emoji { get; set; } = string.Empty;
    [ProtoMember(2)] public int Count { get; set; }
    [ProtoMember(3)] public bool IsCustomEmoji { get; set; }

    // May hold fewer ids than Count. An empty list is not written, so it reads back as null (SkipConstructor).
    [ProtoMember(4)] public List<string>? ReactorUserIds { get; set; } = [];
}
