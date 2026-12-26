using ProtoBuf;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

[ProtoContract(SkipConstructor = true)]
public record CachedChatSummaryMonthlyActivity
{
    [ProtoMember(1)] public int Year { get; set; }
    [ProtoMember(2)] public int Month { get; set; }
    [ProtoMember(3)] public int MessagesCount { get; set; }
    [ProtoMember(4)] public long CharsCount { get; set; }
}
