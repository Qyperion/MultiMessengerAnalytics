using ProtoBuf;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

[ProtoContract(SkipConstructor = true)]
public record CachedChatSummaryLanguageShare
{
    [ProtoMember(1)] public string Language { get; set; } = string.Empty;
    [ProtoMember(2)] public double Fraction { get; set; }
}
