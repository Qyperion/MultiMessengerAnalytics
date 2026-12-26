using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;

/// <param name="SetId">Null where the source did not tell the sticker's pack.</param>
/// <param name="LatestMessageId">The newest message that holds it, for the provider to draw the sticker from.</param>
public sealed record StickerUse(long StickerId, string AltEmoji, long? SetId, int Count, string LatestMessageId);

/// <param name="DistinctStickers">How many of the pack's stickers were sent.</param>
/// <param name="Cover">The pack's most sent sticker, the one with the smaller id of a tie.</param>
public sealed record StickerPackUse(long SetId, long AccessHash, int Count, int DistinctStickers, StickerUse Cover);

/// <summary>Stickers a person sent, by sticker and by pack; only those whose id the source tells. A forwarded sticker
/// was picked by someone else and is left out.</summary>
public sealed class StickerStatistics
{
    public const int TopStickersCount = 5;
    public const int TopPacksCount = 5;

    private readonly Dictionary<long, int> _usesByPack = [];

    public int MessagesCount { get; }
    public int StickersCount { get; }

    /// <summary>0..1; null without a message.</summary>
    public double? Share => MessagesCount > 0 ? (double)StickersCount / MessagesCount : null;

    public int DistinctStickers { get; }
    public int DistinctPacks => Packs.Count;

    /// <summary>Most sent first.</summary>
    public IReadOnlyList<StickerUse> TopStickers { get; }

    /// <summary>Every pack, most sent first.</summary>
    public IReadOnlyList<StickerPackUse> Packs { get; }

    public IReadOnlyList<StickerPackUse> TopPacks { get; }

    public bool HasStickers => StickersCount > 0;

    public StickerStatistics(IReadOnlyCollection<Message> messages)
    {
        var stickers = new Dictionary<long, StickerTally>();
        var packs = new Dictionary<long, PackTally>();

        foreach (var message in messages)
        {
            var media = message.Media;
            if (message.IsForwarded || media.Type != MediaType.Sticker || media.StickerId is not { } stickerId)
                continue;

            StickersCount++;
            if (!stickers.TryGetValue(stickerId, out var sticker))
                stickers[stickerId] = sticker = new StickerTally(stickerId, media);
            sticker.Add(message);

            if (media.StickerSetId is not { } setId)
                continue;

            _usesByPack[setId] = _usesByPack.GetValueOrDefault(setId) + 1;
            if (!packs.TryGetValue(setId, out var pack))
                packs[setId] = pack = new PackTally(media.StickerSetAccessHash ?? 0);
            pack.Stickers.Add(sticker);
        }

        MessagesCount = messages.Count;
        DistinctStickers = stickers.Count;
        TopStickers = MostSentFirst(stickers.Values)
            .Take(TopStickersCount)
            .Select(sticker => sticker.ToUse())
            .ToList();
        Packs = packs
            .OrderByDescending(entry => _usesByPack[entry.Key])
            .ThenBy(entry => entry.Key)
            .Select(entry => new StickerPackUse(
                entry.Key, entry.Value.AccessHash, _usesByPack[entry.Key], entry.Value.Stickers.Count,
                MostSentFirst(entry.Value.Stickers).First().ToUse()))
            .ToList();
        TopPacks = [.. Packs.Take(TopPacksCount)];
    }

    public int UsesOfPack(long setId) => _usesByPack.GetValueOrDefault(setId);

    private static IOrderedEnumerable<StickerTally> MostSentFirst(IEnumerable<StickerTally> stickers) =>
        stickers.OrderByDescending(sticker => sticker.Count).ThenBy(sticker => sticker.StickerId);

    private sealed class StickerTally(long stickerId, Models.Media media)
    {
        private DateTime _latestDate = DateTime.MinValue;
        private string _latestMessageId = string.Empty;

        public long StickerId { get; } = stickerId;

        public int Count { get; private set; }

        public void Add(Message message)
        {
            Count++;
            if (message.Date < _latestDate)
                return;

            _latestDate = message.Date;
            _latestMessageId = message.MessageId;
        }

        public StickerUse ToUse() =>
            new(StickerId, media.StickerAltEmoji, media.StickerSetId, Count, _latestMessageId);
    }

    private sealed class PackTally(long accessHash)
    {
        public long AccessHash { get; } = accessHash;
        public HashSet<StickerTally> Stickers { get; } = [];
    }
}
