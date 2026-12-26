using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

using ProtoBuf;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

[ProtoContract(SkipConstructor = true)]
public record CachedChatSummaryForwardSource
{
    [ProtoMember(1)] public string Name { get; set; } = string.Empty;
    [ProtoMember(2)] public bool IsHidden { get; set; }
    [ProtoMember(3)] public int Count { get; set; }
    [ProtoMember(4)] public string? SourceUserId { get; set; }

    public static CachedChatSummaryForwardSource FromSource(ChatSummaryForwardSource source) => new()
    {
        Name = source.Name,
        IsHidden = source.IsHidden,
        Count = source.Count,
        SourceUserId = source.SourceUserId,
    };

    public ChatSummaryForwardSource ToSource() => new()
    {
        Name = Name,
        IsHidden = IsHidden,
        Count = Count,
        SourceUserId = SourceUserId,
    };
}

[ProtoContract(SkipConstructor = true)]
public record CachedChatSummarySharedItem
{
    // A hash spreads over all 64 bits, where a varint would take ten bytes.
    [ProtoMember(1, DataFormat = DataFormat.FixedSize)] public long Key { get; set; }
    [ProtoMember(2)] public DateTime Date { get; set; }
    [ProtoMember(3)] public bool IsOwner { get; set; }

    public static CachedChatSummarySharedItem FromItem(ChatSummarySharedItem item) => new()
    {
        Key = item.Key,
        Date = item.Date,
        IsOwner = item.IsOwner,
    };

    public ChatSummarySharedItem ToItem() => new()
    {
        Key = Key,
        Date = Date,
        IsOwner = IsOwner,
    };
}

[ProtoContract(SkipConstructor = true)]
public record CachedChatSummaryStickerPack
{
    [ProtoMember(1)] public long SetId { get; set; }
    [ProtoMember(2)] public long AccessHash { get; set; }
    [ProtoMember(3)] public int Count { get; set; }
    [ProtoMember(4)] public long CoverStickerId { get; set; }
    [ProtoMember(5)] public string CoverAltEmoji { get; set; } = string.Empty;
    [ProtoMember(6)] public string CoverMessageId { get; set; } = string.Empty;

    public static CachedChatSummaryStickerPack FromPack(ChatSummaryStickerPack pack) => new()
    {
        SetId = pack.SetId,
        AccessHash = pack.AccessHash,
        Count = pack.Count,
        CoverStickerId = pack.CoverStickerId,
        CoverAltEmoji = pack.CoverAltEmoji,
        CoverMessageId = pack.CoverMessageId,
    };

    public ChatSummaryStickerPack ToPack() => new()
    {
        SetId = SetId,
        AccessHash = AccessHash,
        Count = Count,
        CoverStickerId = CoverStickerId,
        CoverAltEmoji = CoverAltEmoji,
        CoverMessageId = CoverMessageId,
    };
}
