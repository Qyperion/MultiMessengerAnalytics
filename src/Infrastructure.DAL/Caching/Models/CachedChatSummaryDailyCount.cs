using ProtoBuf;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

[ProtoContract(SkipConstructor = true)]
public record CachedChatSummaryDailyCount
{
    [ProtoMember(1)] public DateTime Date { get; set; }
    [ProtoMember(2)] public int MessagesCount { get; set; }
}
