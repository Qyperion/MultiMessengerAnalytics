using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;
using static MultiMessengerAnalytics.Application.Models.StatisticsDisplayConstants;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class MediaStatisticsTabComponent : StatisticsTabBase
{
    protected IReadOnlyList<MediaComparisonViewModel> MediaComparisonViewModels =>
        GetOrCompute(nameof(MediaComparisonViewModels), GetComparisonViewModels);

    private static readonly MediaType[] BreakdownTypes =
    [
        MediaType.Photo,
        MediaType.Video,
        MediaType.VoiceMsg,
        MediaType.File,
        MediaType.Sticker,
        MediaType.SharedReel,
        MediaType.SharedPost,
        MediaType.SharedStory,
    ];

    protected GroupBreakdown MediaBreakdown => BuildBreakdown(
        nameof(MediaBreakdown),
        rankMetric: user => user.MediaStatistics.TotalMediaCount,
        columns:
        [
            BreakdownColumn.Sum("Media", m => m.MediaStatistics.TotalMediaCount),
            .. BreakdownTypes
                .Where(MediaTypes.Contains)
                .Select(type => BreakdownColumn.Sum(MediaTypeLabels.Plural(type), m => m.MediaStatistics.CountOf(type))),
            .. ShownIf(TellsMediaDetails,
                new BreakdownColumn("Size", members => new ByteSize(members.Sum(m => m.MediaStatistics.TotalMediaSize.Bytes)).ToString(),
                    SortValue: m => m.MediaStatistics.TotalMediaSize.Bytes)),
        ]);

    /// <summary>Links come below the totals they are not part of; what went through a bot and the commands typed come
    /// after them, only where the chat has any.</summary>
    protected IReadOnlyList<TableStatItem> TableStats => GetOrCompute(nameof(TableStats), BuildTableStats);

    private TableStatItem[] BuildTableStats() =>
    [
        .. MediaTypeCounters.FilesOf(MediaTypes)
            .OrderByDescending(AllMedia.CountOf)
            .Select(PairStatRows.MediaCount),
        PairStatRows.TotalMediaFiles,
        .. ShownIf(TellsMediaDetails,
            Stat("Total media size", stats => stats.MediaStatistics.TotalMediaSize.ToString(),
                magnitude: stats => stats.MediaStatistics.TotalMediaSize.Bytes)),
        PairStatRows.Links,
        .. ShownIf(HasBots, CountStat("Sent through a bot", stats => stats.BotUsage.ViaBotCount, tooltip: BotsHint)),
        .. ShownIf(HasCommands, CountStat("Bot commands", stats => stats.BotUsage.CommandsCount, tooltip: CommandsHint)),
    ];

    /// <summary>A bar per type split between the two by their shares of it: the counts of the few types beside the many
    /// photos would be bars of no height. The table beside the donut has the counts.</summary>
    protected ApexChartOptions<MediaComparisonViewModel> ComparisonChartOptions => GetOrCompute(nameof(ComparisonChartOptions), () =>
        CreateShareOfRowBarOptions<MediaComparisonViewModel>(SeriesColors, nameAxisTitle: "Media type", valueAxisTitle: "Share of the type"));

    protected int CompositionSpan => IsGroup ? GridSpans.FullRow : GridSpans.HalfRow;

    protected int MediaDonutHeight => IsGroup ? ChartHeights.Pie : DonutBesideStatsTableHeightPx;

    private const int DonutBesideStatsTableHeightPx = 584;

    private List<MediaComparisonViewModel> GetComparisonViewModels()
    {
        var realUsers = UsersStatistics;
        if (realUsers.Count < 2)
            return [];

        var visibleTypes = MediaTypeCounters.Files
            .Where(type => realUsers.Any(user => user.MediaStatistics.CountOf(type) > 0))
            .OrderByDescending(type => realUsers.Sum(user => user.MediaStatistics.CountOf(type)))
            .ToList();

        var result = new List<MediaComparisonViewModel>();
        foreach (var type in visibleTypes)
        {
            foreach (var user in realUsers)
            {
                result.Add(new MediaComparisonViewModel
                {
                    MediaType = MediaTypeLabels.Plural(type),
                    UserName = ResolveMemberName(user),
                    Count = user.MediaStatistics.CountOf(type),
                });
            }
        }

        return result;
    }

    protected MediaStatistics AllMedia => AllUsersStatistics.MediaStatistics;

    // Decided by what the source can send, not by a zero: a source without files has no extensions to rank.
    protected bool ShowsFileExtensions => MediaTypes.Contains(MediaType.File);

    protected bool HasDiceRolls => AllMedia.DiceStats.Count > 0;

    // Beside the dice the extensions keep half the row, their tree above the table; alone they take the row and put the two side by side.
    protected int ExtensionsSpan => HasDiceRolls ? GridSpans.HalfRow : GridSpans.FullRow;

    protected bool ExtensionsSideBySide => !HasDiceRolls && ExtensionTiles.Count >= TreemapTile.MinTilesToDraw;

    protected string NoFileNamesText => AllMedia.CountOf(MediaType.File) == 0
        ? $"No files {InChatOrPeriod}."
        : $"No named files {InChatOrPeriod}.";

    protected bool HasLinks => AllMedia.Links.Count > 0;

    protected string NoLinksText => $"No links {InChatOrPeriod}.";

    protected IReadOnlyList<TreemapTile> ExtensionTiles => GetOrCompute(nameof(ExtensionTiles), () =>
        TreemapTile.TopWithRest(AllMedia.FileExtensions, TopLists.Rows, extension => extension.Extension, extension => extension.Count));

    protected IReadOnlyList<TreemapTile> HostTiles => GetOrCompute(nameof(HostTiles), () =>
        TreemapTile.Top(AllMedia.Links, StatisticsDisplayConstants.Links.TreemapTopHosts, host => host.Host, host => host.LinksCount));

    protected IReadOnlyList<FileExtensionCount> ExtensionRows =>
        GetOrCompute(nameof(ExtensionRows), BuildExtensionRows);

    private IReadOnlyList<FileExtensionCount> BuildExtensionRows()
    {
        var (top, tail) = GroupPresentationContext.SplitTopK(AllMedia.FileExtensions, TopLists.Rows);
        if (tail.Count == 0)
            return top;

        return [.. top, new FileExtensionCount(GroupPresentationContext.OthersLabel(tail.Count), tail.Sum(extension => extension.Count))];
    }

    protected bool TellsAlbums => Tells(SourceData.Albums);

    protected bool TellsMediaDetails => Tells(SourceData.MediaDetails);

    protected string? LeftOutNote =>
        MissingNote(SourceData.Albums | SourceData.MediaDetails | SourceData.StickerPacks | SourceData.InlineBots | SourceData.Polls);

    protected string LargestAlbumText => AllMedia.LargestAlbum is { } album
        ? NumberFormat.Quantity(album.MessageCount, "item")
        : Placeholder.Missing;

    protected string? LargestAlbumCaption => AllMedia.LargestAlbum is { } album
        ? $"by {ResolveUserName(album.FromId)} · {DayLabel(album.Date)}"
        : null;

    protected bool HasAudioPlayTime => TellsMediaDetails && AllMedia.AudioTotalDuration > TimeSpan.Zero;
    protected string AudioPlayTimeText => DurationFormat.FromSeconds(AllMedia.AudioTotalDuration.TotalSeconds);

    private const int NamedInHint = 5;

    private BotUsageStatistics ChatBots => AllUsersStatistics.BotUsage;

    protected bool TellsInlineBots => Tells(SourceData.InlineBots);

    protected bool HasBots => TellsInlineBots && ChatBots.ViaBotCount > 0;

    // A command is a mark the source puts in the text.
    protected bool HasCommands => Tells(SourceData.TextEntities) && ChatBots.Commands.Count > 0;

    /// <summary>A private chat has too little of either for a card: there they are rows of the media table.</summary>
    protected bool ShowsBotCards => IsGroup && (HasBots || HasCommands);

    protected int BotCardSpan => HasCommands ? GridSpans.HalfRow : GridSpans.FullRow;

    protected int CommandCardSpan => HasBots ? GridSpans.HalfRow : GridSpans.FullRow;

    protected string BotsHint =>
        $"Messages written with an inline bot, such as a GIF or a sticker search: {Named(ChatBots.Bots, bot => $"{BotName(bot)} {NumberFormat.Integer(bot.Messages)}")}.";

    protected string CommandsHint =>
        "Bot commands typed in a message, a command addressed to one bot counting as the command itself: " +
        $"{Named(ChatBots.Commands, command => $"{command.Command} {NumberFormat.Integer(command.Uses)}")}.";

    private static string BotName(BotUse bot) => MemberDisplayName.Of(bot.BotName, bot.BotId);

    private static string Named<T>(IReadOnlyList<T> items, Func<T, string> name)
    {
        var named = string.Join(", ", items.Take(NamedInHint).Select(name));
        return items.Count > NamedInHint ? $"{named} and {NumberFormat.Integer(items.Count - NamedInHint)} more" : named;
    }

    protected GroupBreakdown BotBreakdown => BuildBreakdown(
        nameof(BotBreakdown),
        rankMetric: user => user.BotUsage.ViaBotCount,
        columns:
        [
            BreakdownColumn.Sum("Through a bot", u => u.BotUsage.ViaBotCount),
            BreakdownColumn.PerMember("Share of messages", u => u.BotUsage.ViaBotShare, NumberFormat.Percent),
        ]);

    protected IReadOnlyList<BotRow> BotRows => GetOrCompute(nameof(BotRows), () =>
        (IReadOnlyList<BotRow>)ChatBots.Bots
            .Take(TopLists.Rows)
            .Select(bot => new BotRow(bot.BotId, BotName(bot), bot.Messages, MostBy(user => user.BotUsage.MessagesThrough(bot.BotId))))
            .ToList());

    protected IReadOnlyList<CommandRow> CommandRows => GetOrCompute(nameof(CommandRows), () =>
        (IReadOnlyList<CommandRow>)ChatBots.Commands
            .Take(TopLists.Rows)
            .Select(command => new CommandRow(command.Command, command.Uses, MostBy(user => user.BotUsage.UsesOf(command.Command))))
            .ToList());

    private StickerStatistics ChatStickers => AllUsersStatistics.Stickers;

    protected bool TellsStickerPacks => Tells(SourceData.StickerPacks);

    protected bool HasStickers => TellsStickerPacks && ChatStickers.HasStickers;

    protected ConversationKind ConversationKind => Statistics.DialogKind.ToConversationKind();

    protected static IReadOnlyList<TableStatItem> StickerStats { get; } =
    [
        CountStat("Stickers sent", s => s.Stickers.StickersCount),
        TableStatItem.Measure("Share of messages", s => s.Stickers.Share, NumberFormat.Percent),
        CountStat("Different stickers", s => s.Stickers.DistinctStickers),
        CountStat("Different packs", s => s.Stickers.DistinctPacks),
    ];

    protected GroupBreakdown StickerBreakdown => BuildBreakdown(
        nameof(StickerBreakdown),
        rankMetric: user => user.Stickers.StickersCount,
        columns:
        [
            BreakdownColumn.Sum("Stickers", u => u.Stickers.StickersCount),
            BreakdownColumn.PerMember("Share of messages", u => u.Stickers.Share, NumberFormat.Percent),
            BreakdownColumn.PerMember("Different stickers", u => u.Stickers.DistinctStickers, NumberFormat.Integer),
            BreakdownColumn.PerMember("Different packs", u => u.Stickers.DistinctPacks, NumberFormat.Integer),
        ]);

    /// <summary>A pair shows each side; a group shows the whole chat, where a pack also names who sends it most, and
    /// the owner.</summary>
    protected IReadOnlyList<StickerColumn> StickerColumns => GetOrCompute(nameof(StickerColumns), () =>
    {
        var members = IsGroup
            ? Statistics.ParticipantsStatistics.Where(member => ResolveMemberId(member) == OwnerId)
            : UsersStatistics;
        IEnumerable<StickerColumn> whole = IsGroup
            ? [new StickerColumn("Whole chat", null, null, PackRowsOf(ChatStickers, "the", namesSender: true), ChatStickers.TopStickers)]
            : [];
        return (IReadOnlyList<StickerColumn>)
        [
            .. whole,
            .. members
                .Where(member => member.Stickers.HasStickers)
                .Select(member => new StickerColumn(
                    ResolveMemberName(member), ResolveMemberId(member), ColorOfMember(ResolveMemberId(member)),
                    PackRowsOf(member.Stickers, "their", namesSender: false), member.Stickers.TopStickers)),
        ];
    });

    protected string StickersNote => (IsGroup
        ? $"The sticker packs used most and the stickers sent most by the whole chat{(StickerColumns.Count > 1 ? ", and by you" : string.Empty)}"
        : "The sticker packs each person sends from most and their most sent stickers")
        + "; a forwarded sticker is not counted.";

    private List<StickerPackRow> PackRowsOf(StickerStatistics stickers, string whose, bool namesSender)
    {
        int mostSent = stickers.TopPacks.Select(pack => pack.Count).DefaultIfEmpty(0).Max();
        return stickers.TopPacks
            .Select(pack =>
            {
                var meta = $"{NumberFormat.Percent((double)pack.Count / stickers.StickersCount)} of {whose} stickers · " +
                    $"{NumberFormat.Integer(pack.DistinctStickers)} different";
                if (namesSender)
                    meta += $" · mostly {MostBy(user => user.Stickers.UsesOfPack(pack.SetId))}";
                return new StickerPackRow(pack.SetId, pack.AccessHash, pack.Cover, pack.Count, meta, CssPercent.Of(100.0 * pack.Count / mostSent));
            })
            .ToList();
    }

    protected PollStatistics ChatPolls => Statistics.Polls;

    protected bool TellsPolls => Tells(SourceData.Polls);

    protected bool HasPolls => TellsPolls && ChatPolls.HasPolls;

    protected string PollsNote =>
        $"Polls asked here, with their votes as loaded. Turnout counts the voters against the {NumberFormat.Quantity(ChatPolls.Participants, "person", "people")} who wrote in this chat.";

    protected static string TurnoutHint =>
        "Voters per person who wrote in the chat, averaged over the polls; above 100% when people who never wrote voted too.";

    protected static string AgreementHint =>
        "The share of a poll's voters who chose its leading option, averaged over the polls with a vote.";

    protected string PollKindsCaption => string.Join(" · ",
        new[]
        {
            (ChatPolls.ClosedCount, "closed"),
            (ChatPolls.QuizCount, NumberFormat.Noun(ChatPolls.QuizCount, "quiz", "quizzes")),
            (ChatPolls.MultipleChoiceCount, "multiple answers"),
        }
        .Where(kind => kind.Item1 > 0)
        .Select(kind => $"{NumberFormat.Integer(kind.Item1)} {kind.Item2}"));

    protected string AverageTurnoutText => ChatPolls.AverageTurnout is { } turnout ? NumberFormat.Percent(turnout) : Placeholder.Missing;

    protected string AverageAgreementText =>
        ChatPolls.AverageAgreement is { } agreement ? NumberFormat.Percent(agreement) : Placeholder.Missing;

    protected string OwnerVotedText => $"{NumberFormat.Integer(ChatPolls.OwnerVotedCount)} of {NumberFormat.Integer(ChatPolls.PollsCount)}";

    protected string PollAuthorsLine => "Asked by: " + string.Join(" · ",
        ChatPolls.ByAuthor.Select(author => $"{ResolveUserName(author.AuthorId)} {NumberFormat.Integer(author.Polls)}"));

    protected IReadOnlyList<PollBlock> PollBlocks => GetOrCompute(nameof(PollBlocks), () =>
        (IReadOnlyList<PollBlock>)ChatPolls.Polls
            .Select(entry => new PollBlock(entry.Message.MessageId, entry.Poll, PollMetaOf(entry), ContextAt(entry.Message.MessageId, "Poll")))
            .ToList());

    private string PollMetaOf(PollEntry entry)
    {
        string voted = entry.Poll.TotalVoters is { } voters
            ? $"{NumberFormat.Integer(voters)} voted" + (entry.Turnout is { } turnout ? $" ({NumberFormat.Percent(turnout)})" : string.Empty)
            : "no results";
        string[] parts =
        [
            DayLabel(entry.Message.Date),
            ResolveUserName(entry.Message.FromId),
            voted,
            PollOptionBars.KindsOf(entry.Poll),
        ];
        return string.Join(" · ", parts.Where(part => part.Length > 0));
    }

    private string MostBy(Func<UserMessagesStatistics, int> count)
    {
        var top = Statistics.ParticipantsStatistics.MaxBy(count);
        return top is not null && count(top) > 0
            ? $"{ResolveMemberName(top)} · {NumberFormat.Integer(count(top))}"
            : Placeholder.Missing;
    }
}

public sealed record BotRow(string BotId, string Name, int Messages, string MostBy);

public sealed record CommandRow(string Command, int Uses, string MostBy);
