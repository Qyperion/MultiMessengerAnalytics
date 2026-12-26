using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;

public sealed class MediaStatistics
{
    private const string ClassicDieEmoji = "🎲";

    public MediaCounts Counts { get; private set; } = MediaCounts.None;
    public int LinksCount { get; private set; }
    public IReadOnlyList<LinkHostAggregate> Links { get; private set; } = [];
    public int TotalMediaCount => Counts.Total;
    public ByteSize TotalMediaSize { get; private set; }

    /// <summary>Known durations only, so a source that carries none undercounts.</summary>
    public TimeSpan AudioTotalDuration { get; private set; }

    /// <summary>Of <see cref="MediaType.File"/> media only: a sticker, a voice message or a video has a file name too,
    /// but is not a file the people sent.</summary>
    public IReadOnlyList<FileExtensionCount> FileExtensions { get; private set; } = [];

    /// <summary>On top of the per-message media counts, never instead of them.</summary>
    public int AlbumsCount { get; private set; }

    public AlbumAggregate? LargestAlbum { get; private set; }

    public IReadOnlyList<DiceEmojiStat> DiceStats { get; private set; } = [];

    /// <exception cref="ArgumentOutOfRangeException"><see cref="MediaType.None"/> counts nothing.</exception>
    public int CountOf(MediaType type) => type == MediaType.WebLink ? LinksCount : Counts[type];

    /// <param name="linksOf">Which links of a message count: a channel's leave out its signature's. All when not given.</param>
    public MediaStatistics(MessagesCache cache, Func<MessageFacts, IReadOnlyList<LinkInfo>>? linksOf = null)
    {
        CalculateStats(cache, linksOf ?? AllLinksOf);
    }

    private static IReadOnlyList<LinkInfo> AllLinksOf(MessageFacts fact) =>
        LinkParser.ResolveLinks(fact.Message, fact.TextLinks, fact.EntitiesAreComplete);

    private void CalculateStats(MessagesCache cache, Func<MessageFacts, IReadOnlyList<LinkInfo>> linksOf)
    {
        double audioDurationSeconds = 0;
        var extensionCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var albums = new Dictionary<string, AlbumAccumulator>(StringComparer.Ordinal);
        var diceRolls = new Dictionary<string, DiceAccumulator>(StringComparer.Ordinal);
        var types = new List<MediaType>();

        foreach (var message in cache.AllMessages)
        {
            var media = message.Media;
            if (media.Type == MediaType.None)
                continue;

            TotalMediaSize += media.Size;
            types.Add(media.Type);
            if (media.Type == MediaType.Audio && media.DurationSeconds > 0)
                audioDurationSeconds += media.DurationSeconds;
            if (media.Type == MediaType.Dice)
                AccumulateDice(diceRolls, media);

            if (media.Type == MediaType.File)
                AccumulateExtension(extensionCounts, media.FileName);
            AccumulateAlbum(albums, message);
        }

        Counts = MediaCounts.Count(types);
        AudioTotalDuration = TimeSpan.FromSeconds(audioDurationSeconds);
        FileExtensions = RankExtensions(extensionCounts);
        AlbumsCount = albums.Count;
        LargestAlbum = PickLargestAlbum(albums);
        DiceStats = RankDice(diceRolls);

        CalculateLinksInfo(cache.TextFacts, linksOf);
    }

    private static List<FileExtensionCount> RankExtensions(Dictionary<string, int> extensionCounts) =>
        extensionCounts
            .OrderByDescending(pair => pair.Value)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new FileExtensionCount(pair.Key, pair.Value))
            .ToList();

    private static AlbumAggregate? PickLargestAlbum(Dictionary<string, AlbumAccumulator> albums) =>
        albums
            .OrderByDescending(pair => pair.Value.MessageCount)
            .ThenBy(pair => pair.Value.FirstDate)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new AlbumAggregate(pair.Value.MessageCount, pair.Value.FirstDate, pair.Value.FirstFromId))
            .FirstOrDefault();

    private static List<DiceEmojiStat> RankDice(Dictionary<string, DiceAccumulator> diceRolls) =>
        diceRolls
            .OrderByDescending(pair => pair.Value.Count)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new DiceEmojiStat(pair.Key, pair.Value.Count, pair.Value.MinValue, pair.Value.MaxValue))
            .ToList();

    private static void AccumulateDice(Dictionary<string, DiceAccumulator> diceRolls, Models.Media media)
    {
        // A DiceValue below 1 carries no roll.
        if (media.DiceValue < 1)
            return;

        // Folded here rather than at mapping so already-cached rolls join the classic die without a re-download.
        var emoji = string.IsNullOrWhiteSpace(media.DiceEmoji) ? ClassicDieEmoji : media.DiceEmoji;

        if (diceRolls.TryGetValue(emoji, out var accumulator))
        {
            accumulator.Count++;
            accumulator.MinValue = Math.Min(accumulator.MinValue, media.DiceValue);
            accumulator.MaxValue = Math.Max(accumulator.MaxValue, media.DiceValue);
        }
        else
        {
            diceRolls[emoji] = new DiceAccumulator
            {
                Count = 1,
                MinValue = media.DiceValue,
                MaxValue = media.DiceValue,
            };
        }
    }

    private static void AccumulateExtension(Dictionary<string, int> extensionCounts, string fileName)
    {
        if (string.IsNullOrEmpty(fileName))
            return;

        string extension = Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();
        if (extension.Length == 0)
            return;

        extensionCounts.Increment(extension);
    }

    private static void AccumulateAlbum(Dictionary<string, AlbumAccumulator> albums, Message message)
    {
        if (string.IsNullOrEmpty(message.GroupedId))
            return;

        if (albums.TryGetValue(message.GroupedId, out var accumulator))
        {
            accumulator.MessageCount++;
            if (message.Date < accumulator.FirstDate)
            {
                accumulator.FirstDate = message.Date;
                accumulator.FirstFromId = message.FromId;
            }
        }
        else
        {
            albums[message.GroupedId] = new AlbumAccumulator
            {
                MessageCount = 1,
                FirstDate = message.Date,
                FirstFromId = message.FromId,
            };
        }
    }

    private sealed class AlbumAccumulator
    {
        public int MessageCount;
        public DateTime FirstDate;
        public string FirstFromId = string.Empty;
    }

    private sealed class DiceAccumulator
    {
        public int Count;
        public int MinValue;
        public int MaxValue;
    }

    private void CalculateLinksInfo(IReadOnlyList<MessageFacts> textFacts, Func<MessageFacts, IReadOnlyList<LinkInfo>> linksOf)
    {
        var links = new List<LinkInfo>();

        foreach (var fact in textFacts)
        {
            var message = fact.Message;
            foreach (LinkInfo link in linksOf(fact))
            {
                links.Add(new LinkInfo(link.Url, link.Host)
                {
                    MessageDate = message.Date,
                    FromId = message.FromId,
                });
            }
        }

        LinksCount = links.Count;
        Links = links
            .GroupBy(link => LinkParser.SiteGroupOf(link.Host))
            .Select(grouping => new LinkHostAggregate(grouping.Key, grouping.ToArray()))
            .OrderByDescending(linkHostAggregate => linkHostAggregate.LinksCount)
            .ToList();
    }
}
