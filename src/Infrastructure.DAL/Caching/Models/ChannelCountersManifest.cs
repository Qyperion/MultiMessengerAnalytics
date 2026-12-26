using ProtoBuf;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

/// <summary>Written by a refresh that went through whole, and once by the first load, which downloads every counter: a
/// failed refresh never overclaims freshness.</summary>
[ProtoContract(SkipConstructor = true)]
public record ChannelCountersManifest
{
    [ProtoMember(1)] public DateTime RefreshedAtUtc { get; set; }
}
