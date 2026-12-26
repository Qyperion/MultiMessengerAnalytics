using ProtoBuf;

namespace MultiMessengerAnalytics.ConversationProvider.Models.Base;

[ProtoContract(SkipConstructor = true)]
public class DtoForwardInfo
{
    /// <summary>Empty when the source is a chat/channel or hidden.</summary>
    [ProtoMember(1)] public string SourceUserId { get; set; } = string.Empty;

    /// <summary>Empty when the peer was not resolvable at download time.</summary>
    [ProtoMember(2)] public string SourceName { get; set; } = string.Empty;

    /// <summary>UTC.</summary>
    [ProtoMember(3)] public DateTime OriginalDate { get; set; }
}
