using ProtoBuf;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

[ProtoContract(SkipConstructor = true)]
public record CachedChatSummaryOwnerDay
{
    [ProtoMember(1)] public DateTime Day { get; set; }
    [ProtoMember(2)] public int FirstMinute { get; set; }
    [ProtoMember(3)] public int LastMinute { get; set; }
}
