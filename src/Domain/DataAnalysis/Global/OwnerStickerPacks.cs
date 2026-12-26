using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <param name="TopChat">The chat the pack is sent to most, the smaller id of a tie.</param>
/// <param name="Cover">The pack's cover in <paramref name="TopChat"/>.</param>
public sealed record OwnerStickerPack(
    long SetId, long AccessHash, int Stickers, int Chats, ContentChat TopChat, int TopChatStickers, ChatSummaryStickerPack Cover);

/// <summary>The sticker packs the owner sends from, merged on display from the summaries of private chats and groups
/// together: a person's packs are theirs wherever they write.</summary>
public sealed class OwnerStickerPacks
{
    /// <summary>What a summary keeps of the owner's packs in one chat.</summary>
    public const int MaxPacksPerChat = 50;

    /// <summary>The most sent first.</summary>
    public IReadOnlyList<OwnerStickerPack> Packs { get; }

    /// <summary>Of the kept packs.</summary>
    public int StickersCount { get; }

    public OwnerStickerPacks(IEnumerable<ChatSummary> chats)
    {
        ArgumentNullException.ThrowIfNull(chats);

        var byPack = new Dictionary<long, List<(ContentChat Chat, ChatSummaryStickerPack Pack)>>();
        foreach (var chat in chats)
        {
            var where = new ContentChat(chat.DialogKind, chat.DialogId);
            foreach (var pack in chat.OwnerStickerPacks)
            {
                if (!byPack.TryGetValue(pack.SetId, out var uses))
                    byPack[pack.SetId] = uses = [];
                uses.Add((where, pack));
            }
        }

        Packs =
        [
            .. byPack
                .Select(entry =>
                {
                    var top = entry.Value
                        .OrderByDescending(use => use.Pack.Count)
                        .ThenBy(use => use.Chat.DialogId, StringComparer.Ordinal)
                        .First();
                    return new OwnerStickerPack(
                        entry.Key, top.Pack.AccessHash, entry.Value.Sum(use => use.Pack.Count), entry.Value.Count,
                        top.Chat, top.Pack.Count, top.Pack);
                })
                .OrderByDescending(pack => pack.Stickers)
                .ThenBy(pack => pack.SetId),
        ];
        StickersCount = Packs.Sum(pack => pack.Stickers);
    }

    /// <summary>The owner's packs in one chat, as its summary keeps them.</summary>
    public static IReadOnlyList<ChatSummaryStickerPack> Of(StickerStatistics stickers) =>
    [
        .. stickers.Packs
            .Take(MaxPacksPerChat)
            .Select(pack => new ChatSummaryStickerPack
            {
                SetId = pack.SetId,
                AccessHash = pack.AccessHash,
                Count = pack.Count,
                CoverStickerId = pack.Cover.StickerId,
                CoverAltEmoji = pack.Cover.AltEmoji,
                CoverMessageId = pack.Cover.LatestMessageId,
            }),
    ];
}
