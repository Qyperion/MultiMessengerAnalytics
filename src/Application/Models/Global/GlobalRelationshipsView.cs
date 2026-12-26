using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global.Signals;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Membership;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>QuietChats: last message that year and now Fading or Dormant against the corpus end.</summary>
public sealed record LifecycleYearRow(int Year, int NewChats, int QuietChats);

public sealed record RelationshipRecencySlice(RecencyClass Recency, int Count);

public sealed record QuietChatRow(string ChatKey, string Name, DateTime LastMessageDate, int DaysQuiet, RecencyClass Recency);

public sealed record ChatOfYearRow(
    int Year, string WinnerKey, string WinnerName, int WinnerMessages, string? RunnerUpName, int RunnerUpMessages);

/// <summary>Excluded chats score 0, so the breakdown drops them from the ranking and from "Others" alike.</summary>
public sealed record ChatLeague(
    string Key,
    string Title,
    Func<ChatComparisonRow, double> Metric,
    IReadOnlyList<ChatBreakdownColumn> Columns);

/// <summary>Median is null below the turn floor.</summary>
public sealed record ResponseLeagueEntry(int Rank, string ChatKey, string Name, TimeSpan? Median, int MessagesCount);

/// <summary>Richness is MATTR, 0..1; Rank is 1-based among every side that qualifies, so the bottom rows keep their place.</summary>
public sealed record VocabularyRichnessRow(int Rank, string ChatKey, string Name, double Richness, int WordsCount);

/// <summary>Rank counts from its own end of the league: 1 is the steadiest, or the burstiest.</summary>
public sealed record RhythmLeagueRow(int Rank, string ChatKey, string Name, double WithinDay, int MessagesCount);

public sealed record CirclePersonRow(string ChatKey, string Name, int Messages);

public sealed record CircleLayerRow(string Title, IReadOnlyList<CirclePersonRow> People);

public sealed record CircleMoveRow(
    string ChatKey, string Name, CircleMoveKind Kind, int LayerBefore, int LayerNow, int MessagesBefore, int MessagesNow);

public sealed record LanguageMapRow(string ChatKey, string Name, IReadOnlyList<DetectedLang> Languages);

/// <summary>Share is text-weighted, 0..100.</summary>
public sealed record LanguageSplitSlice(string Language, double Share);

public sealed class GlobalRelationshipsView
{
    public GlobalAnalysisResult Result { get; }

    private readonly IReadOnlyList<ChatComparisonRow> _populated;
    private readonly IReadOnlyList<ChatComparisonRow> _eligible;
    private readonly IReadOnlyList<ChatComparisonRow> _leagueRanked;
    private readonly IReadOnlySet<string> _nonHumanChatKeys;
    private readonly DialogKind _scope;
    private readonly GlobalChatNames _chatNames;

    /// <param name="nonHumanChatKeys">The leagues, the vocabulary ranking and the circles skip these chats; every other section
    /// covers all.</param>
    public GlobalRelationshipsView(GlobalAnalysisResult result, DialogKind scope, IReadOnlySet<string>? nonHumanChatKeys = null)
    {
        Result = result;
        _scope = scope;
        _chatNames = new GlobalChatNames(result);
        _nonHumanChatKeys = nonHumanChatKeys ?? new HashSet<string>();
        _populated = result.ChatRows.Where(row => row.Summary.All.MessagesCount > 0).ToList();
        // Floored chats never enter a ranking; their volume still counts toward every merged total elsewhere.
        _eligible = result.ChatRows.Where(row => !row.IsBelowRankingFloor).ToList();
        _leagueRanked = _eligible.Where(IsLeagueRanked).ToList();
        HasNonHumanChats = result.ChatRows.Any(IsNonHuman);

        Lifecycle = BuildLifecycle();
        RecencySlices = BuildRecencySlices();
        QuietChats = BuildQuietChats();
        ChatsOfTheYear = BuildChatsOfTheYear();
        Circles = BuildCircles();
        CircleLayers = BuildCircleLayers();
        CircleMoves = BuildCircleMoves();
        BalanceLeagues = BuildBalanceLeagues();
        InitiativeLeagues = BuildInitiativeLeagues();
        StyleMirroringLeague = BuildStyleMirroringLeague();
        MyRichestVocabulary = BuildMyRichestVocabulary();
        (SteadiestChats, BurstiestChats) = BuildRhythmLeague();
        PartnersRichestVocabulary = BuildPartnersRichestVocabulary();
        IAnswerFastest = BuildResponseLeague(row => row.Summary.OwnerTurnGapMedian);
        TheyAnswerFastest = BuildResponseLeague(row => row.Summary.OthersTurnGapMedian);
        LanguageMap = BuildLanguageMap();
        GlobalLanguageSplit = BuildGlobalLanguageSplit();
    }

    public bool HasNonHumanChats { get; }

    private bool IsNonHuman(ChatComparisonRow row) => _nonHumanChatKeys.Contains(GlobalPresentationContext.ChatKey(row));

    private bool IsLeagueRanked(ChatComparisonRow row) =>
        !row.IsBelowRankingFloor && row.Summary.All.MessagesCount >= Result.Options.MinMessagesPerLeague && !IsNonHuman(row);

    public int LeagueFloor => Result.Options.LeagueFloor;

    private static readonly ChatBreakdownColumn MessagesColumn =
        new("Messages", rows => NumberFormat.Integer(rows.Sum(row => row.Summary.All.MessagesCount)),
            SortValue: row => row.Summary.All.MessagesCount);

    public IReadOnlyList<LifecycleYearRow> Lifecycle { get; }
    public bool HasLifecycle => Lifecycle.Count > 0;

    public IReadOnlyList<RelationshipRecencySlice> RecencySlices { get; }
    public bool HasRecency => RecencySlices.Count > 0;

    public IReadOnlyList<QuietChatRow> QuietChats { get; }
    public bool HasQuietChats => QuietChats.Count > 0;

    private List<LifecycleYearRow> BuildLifecycle()
    {
        if (Result.CorpusStart is not { } start || Result.CorpusEnd is not { } end)
            return [];

        var newByYear = new Dictionary<int, int>();
        var quietByYear = new Dictionary<int, int>();
        foreach (var row in _populated)
        {
            Increment(newByYear, row.Summary.FirstMessageDate.Year);
            if (row.Recency != RecencyClass.Active)
                Increment(quietByYear, row.Summary.LastMessageDate.Year);
        }

        var rows = new List<LifecycleYearRow>();
        for (int year = start.Year; year <= end.Year; year++)
            rows.Add(new LifecycleYearRow(year, newByYear.GetValueOrDefault(year), quietByYear.GetValueOrDefault(year)));
        return rows;
    }

    private List<RelationshipRecencySlice> BuildRecencySlices()
    {
        return new[] { RecencyClass.Active, RecencyClass.Fading, RecencyClass.Dormant }
            .Select(recency => new RelationshipRecencySlice(recency, _populated.Count(row => row.Recency == recency)))
            .Where(slice => slice.Count > 0)
            .ToList();
    }

    private List<QuietChatRow> BuildQuietChats()
    {
        return _populated
            .Where(row => row.Recency != RecencyClass.Active)
            .SelectMany(row => row.DaysQuiet is { } daysQuiet
                ? new[] { new QuietChatRow(GlobalPresentationContext.ChatKey(row), _chatNames.Of(row), row.Summary.LastMessageDate, daysQuiet, row.Recency) }
                : [])
            // The freshest silences first: those are the ones still worth a message.
            .OrderBy(row => row.DaysQuiet)
            .ThenBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public IReadOnlyList<ChatOfYearRow> ChatsOfTheYear { get; }
    public bool HasChatsOfTheYear => ChatsOfTheYear.Count > 0;

    private List<ChatOfYearRow> BuildChatsOfTheYear()
    {
        var rows = new List<ChatOfYearRow>();
        foreach (var entry in Result.ChatsOfTheYear)
        {
            string winnerKey = GlobalPresentationContext.ChatKey(entry.Chat.DialogKind, entry.Chat.DialogId);

            // Ordered like the domain's winner election, so ties resolve the way the domain would.
            var runnerUp = _eligible
                .Select(row => (Key: GlobalPresentationContext.ChatKey(row),
                                Name: _chatNames.Of(row),
                                Messages: row.Summary.All.MessagesIn(entry.Year)))
                .Where(candidate => candidate.Messages > 0 && candidate.Key != winnerKey)
                .OrderByDescending(candidate => candidate.Messages)
                .ThenBy(candidate => candidate.Key, StringComparer.Ordinal)
                .Select(candidate => ((string Name, int Messages)?)(candidate.Name, candidate.Messages))
                .FirstOrDefault();

            rows.Add(new ChatOfYearRow(
                entry.Year,
                winnerKey,
                _chatNames.Of(entry.Chat),
                entry.MessagesCount,
                runnerUp?.Name,
                runnerUp?.Messages ?? 0));
        }
        return rows;
    }

    /// <summary>Private chats only, bots and the own chat left out; null in the Groups scope.</summary>
    public OwnerCircles? Circles { get; }

    public IReadOnlyList<CircleLayerRow> CircleLayers { get; }

    public IReadOnlyList<CircleMoveRow> CircleMoves { get; }

    public bool HasCircles => Circles is { People.Count: > 0 };

    private static readonly string[] CircleLayerWords = ["Closest", "Close", "Friends", "Acquaintances"];

    private static string CircleLayerName(int layer) =>
        $"{CircleLayerWords[layer]} {NumberFormat.Integer(StatisticsConstants.Circles.LayerBounds[layer])}";

    public static string CircleLayerLabel(int layer) => layer >= OwnerCircles.OutsideLayer
        ? "outside"
        : $"{NumberFormat.Integer(layer == 0 ? 1 : StatisticsConstants.Circles.LayerBounds[layer - 1] + 1)}–{NumberFormat.Integer(StatisticsConstants.Circles.LayerBounds[layer])}";

    private OwnerCircles? BuildCircles() =>
        _scope == DialogKind.Private && ChatSignals.AnchorDay(Result) is { } lastActiveDay
            ? new OwnerCircles(_populated.Where(row => !IsNonHuman(row)).Select(row => row.Summary), lastActiveDay)
            : null;

    private List<CircleLayerRow> BuildCircleLayers()
    {
        if (Circles is not { } circles)
            return [];

        var rows = CircleRowsByDialogId();
        return
        [
            .. StatisticsConstants.Circles.LayerBounds.Select((_, layer) => new CircleLayerRow(
                $"{CircleLayerName(layer)} — ranks {CircleLayerLabel(layer)}",
                [
                    .. circles.People
                        .Where(person => person.Layer == layer)
                        .Select(person => new CirclePersonRow(
                            GlobalPresentationContext.ChatKey(rows[person.DialogId]), _chatNames.Of(rows[person.DialogId]), person.Messages)),
                ])),
        ];
    }

    private List<CircleMoveRow> BuildCircleMoves()
    {
        if (Circles is not { } circles)
            return [];

        var rows = CircleRowsByDialogId();
        return
        [
            .. circles.Moves.Select(move => new CircleMoveRow(
                GlobalPresentationContext.ChatKey(rows[move.DialogId]),
                _chatNames.Of(rows[move.DialogId]),
                move.Kind,
                move.LayerBefore,
                move.LayerNow,
                move.MessagesBefore,
                move.MessagesNow)),
        ];
    }

    private Dictionary<string, ChatComparisonRow> CircleRowsByDialogId() =>
        _populated.ToDictionary(row => row.Summary.DialogId, StringComparer.Ordinal);

    public IReadOnlyList<ChatLeague> BalanceLeagues { get; }

    private IReadOnlyList<ChatLeague> BuildBalanceLeagues() =>
    [
        new("rel:balance-top", "Most balanced",
            row => IsLeagueRanked(row) ? 100.0 * row.Summary.BalanceScore : 0,
            [new ChatBreakdownColumn("Balance", rows => NumberFormat.Percent(rows.Average(row => row.Summary.BalanceScore)),
                SortValue: row => row.Summary.BalanceScore), MessagesColumn]),
        new("rel:balance-bottom", "Most one-sided",
            row => IsLeagueRanked(row) ? 100.0 * OneSidedness(row) : 0,
            [new ChatBreakdownColumn("One-sidedness", rows => NumberFormat.Percent(rows.Average(OneSidedness)),
                SortValue: row => OneSidedness(row)), MessagesColumn]),
    ];

    private static double OneSidedness(ChatComparisonRow row) => 1.0 - row.Summary.BalanceScore;

    /// <summary>A group ranks mine alone: the others' share is all the other members together, so its league would
    /// rank the groups by how many they are.</summary>
    public IReadOnlyList<ChatLeague> InitiativeLeagues { get; }

    private IReadOnlyList<ChatLeague> BuildInitiativeLeagues()
    {
        var mine = new ChatLeague("rel:initiative-mine", "Where I write first",
            row => IsLeagueRanked(row) && row.Summary.OwnerInitiativeSharePercentage is { } share ? MyInitiative(share) : 0,
            [new ChatBreakdownColumn("My initiative", rows => AverageInitiative(rows, MyInitiative),
                SortValue: row => row.Summary.OwnerInitiativeSharePercentage is { } share ? MyInitiative(share) : null), MessagesColumn]);
        if (_scope == DialogKind.Group)
            return [mine];

        const string theirs = "Partner initiative";
        return
        [
            mine,
            new("rel:initiative-theirs", "Who writes to me first",
                row => IsLeagueRanked(row) && row.Summary.OwnerInitiativeSharePercentage is { } share ? PartnerInitiative(share) : 0,
                [new ChatBreakdownColumn(theirs, rows => AverageInitiative(rows, PartnerInitiative),
                    SortValue: row => row.Summary.OwnerInitiativeSharePercentage is { } share ? PartnerInitiative(share) : null), MessagesColumn]),
        ];
    }

    private static double MyInitiative(double ownerSharePercentage) => ownerSharePercentage;

    private static double PartnerInitiative(double ownerSharePercentage) => 100.0 - ownerSharePercentage;

    /// <summary>Always empty in the Groups scope: groups carry no style similarity.</summary>
    public ChatLeague StyleMirroringLeague { get; }

    private ChatLeague BuildStyleMirroringLeague() =>
        new("rel:style", "Style mirroring",
            row => IsLeagueRanked(row) && row.Summary.OwnerPeerStyleSimilarity is { } similarity ? similarity * 100.0 : 0,
            [new ChatBreakdownColumn("Similarity", rows => NumberFormat.PercentValue(rows.Average(row => row.Summary.OwnerPeerStyleSimilarity ?? 0) * 100.0),
                SortValue: row => row.Summary.OwnerPeerStyleSimilarity), MessagesColumn]);

    public bool HasStyleMirroring => _leagueRanked.Any(row => row.Summary.OwnerPeerStyleSimilarity is not null);

    /// <summary>The owner's chats shown from each end of the richness ranking.</summary>
    public const int VocabularyEndRows = 5;

    private const int VocabularyPartnerRows = 10;

    /// <summary>A side's words before its richness is ranked: below it, short chats with a few hundred words take the top.</summary>
    public const int VocabularyMinWords = 5_000;

    /// <summary>The richest and the plainest of the owner's chats, ranked by the owner's own MATTR there.</summary>
    public IReadOnlyList<VocabularyRichnessRow> MyRichestVocabulary { get; }

    /// <summary>Private chats only: a group has no single partner.</summary>
    public IReadOnlyList<VocabularyRichnessRow> PartnersRichestVocabulary { get; }

    public bool HasVocabularyRichness => MyRichestVocabulary.Count > 0 || PartnersRichestVocabulary.Count > 0;

    private List<VocabularyRichnessRow> BuildMyRichestVocabulary()
    {
        var ranked = RankByRichness(row => row.Summary.OwnerVocabularyRichness, row => row.Summary.Owner.WordsCount);
        return ranked.Count <= 2 * VocabularyEndRows
            ? ranked
            : [.. ranked.Take(VocabularyEndRows), .. ranked.TakeLast(VocabularyEndRows)];
    }

    private List<VocabularyRichnessRow> BuildPartnersRichestVocabulary() =>
        _scope == DialogKind.Private
            ? [.. RankByRichness(row => row.Summary.OthersVocabularyRichness, row => row.Summary.Others.WordsCount).Take(VocabularyPartnerRows)]
            : [];

    private List<VocabularyRichnessRow> RankByRichness(Func<ChatComparisonRow, double?> richness, Func<ChatComparisonRow, int> words) =>
    [
        .. _leagueRanked
            .Where(row => words(row) >= VocabularyMinWords)
            .Select(row => (Row: row, Richness: richness(row)))
            .Where(entry => entry.Richness is not null)
            .OrderByDescending(entry => entry.Richness)
            .ThenBy(entry => GlobalPresentationContext.ChatKey(entry.Row), StringComparer.Ordinal)
            .Select((entry, index) => new VocabularyRichnessRow(
                index + 1,
                GlobalPresentationContext.ChatKey(entry.Row),
                _chatNames.Of(entry.Row),
                entry.Richness ?? 0,
                words(entry.Row))),
    ];

    private const int RhythmLeagueRows = 5;

    /// <summary>A short chat's few busy days say little about its rhythm.</summary>
    public const int RhythmLeagueMinMessages = 1_000;

    public int RhythmLeagueFloor => RhythmFloorOf(LeagueFloor);

    public static int RhythmFloorOf(int leagueFloor) => Math.Max(leagueFloor, RhythmLeagueMinMessages);

    /// <summary>Ranked by the burstiness within a day, which the night does not inflate. Below twice the rows the two lists
    /// split the chats in halves, the steadiest taking the larger one, so no chat stands in both.</summary>
    public IReadOnlyList<RhythmLeagueRow> SteadiestChats { get; }

    public IReadOnlyList<RhythmLeagueRow> BurstiestChats { get; }

    public bool HasRhythmLeague => BurstiestChats.Count > 0;

    private (List<RhythmLeagueRow> Steadiest, List<RhythmLeagueRow> Burstiest) BuildRhythmLeague()
    {
        var steadiestFirst = _leagueRanked
            .Where(row => row.Summary.All.MessagesCount >= RhythmLeagueMinMessages && row.Summary.BurstinessWithinDay is not null)
            .Select(row => (Row: row, WithinDay: row.Summary.BurstinessWithinDay ?? 0))
            .OrderBy(entry => entry.WithinDay)
            .ThenBy(entry => GlobalPresentationContext.ChatKey(entry.Row), StringComparer.Ordinal)
            .ToList();
        if (steadiestFirst.Count < 2)
            return ([], []);

        return (
            Ranked(steadiestFirst.Take(Math.Min(RhythmLeagueRows, (steadiestFirst.Count + 1) / 2))),
            Ranked(Enumerable.Reverse(steadiestFirst).Take(Math.Min(RhythmLeagueRows, steadiestFirst.Count / 2))));

        List<RhythmLeagueRow> Ranked(IEnumerable<(ChatComparisonRow Row, double WithinDay)> entries) =>
        [
            .. entries.Select((entry, index) => new RhythmLeagueRow(
                index + 1,
                GlobalPresentationContext.ChatKey(entry.Row),
                _chatNames.Of(entry.Row),
                entry.WithinDay,
                entry.Row.Summary.All.MessagesCount)),
        ];
    }

    private static string AverageInitiative(IReadOnlyList<ChatComparisonRow> rows, Func<double, double> side)
    {
        var reported = rows
            .Select(row => row.Summary.OwnerInitiativeSharePercentage)
            .OfType<double>()
            .ToList();
        return reported.Count > 0 ? NumberFormat.PercentValue(side(reported.Average())) : Placeholder.Missing;
    }

    public IReadOnlyList<ResponseLeagueEntry> IAnswerFastest { get; }
    public IReadOnlyList<ResponseLeagueEntry> TheyAnswerFastest { get; }

    public bool HasResponseData =>
        IAnswerFastest.Any(entry => entry.Median is not null) || TheyAnswerFastest.Any(entry => entry.Median is not null);

    private List<ResponseLeagueEntry> BuildResponseLeague(Func<ChatComparisonRow, TimeSpan?> median)
    {
        return _leagueRanked
            .Select(row => (Key: GlobalPresentationContext.ChatKey(row),
                            Name: _chatNames.Of(row),
                            Median: median(row),
                            Messages: row.Summary.All.MessagesCount))
            .OrderBy(entry => entry.Median is null)
            .ThenBy(entry => entry.Median ?? TimeSpan.Zero)
            .ThenBy(entry => entry.Key, StringComparer.Ordinal)
            .Select((entry, index) => new ResponseLeagueEntry(index + 1, entry.Key, entry.Name, entry.Median, entry.Messages))
            .ToList();
    }

    public IReadOnlyList<LanguageMapRow> LanguageMap { get; }
    public bool HasLanguageMap => LanguageMap.Count > 0;

    /// <summary>The listed languages, then <see cref="DetectedLanguageRows.OtherName"/>: adds up to 100.</summary>
    public IReadOnlyList<LanguageSplitSlice> GlobalLanguageSplit { get; }
    public bool HasGlobalLanguageSplit => GlobalLanguageSplit.Count > 0;

    private List<LanguageMapRow> BuildLanguageMap()
    {
        return Result.ChatRows
            .Select(row => new LanguageMapRow(
                GlobalPresentationContext.ChatKey(row),
                _chatNames.Of(row),
                row.Summary.Owner.Languages.Where(language => ListedLanguage.Is(language, row.Summary.Owner.TextMessagesCount)).ToList()))
            .Where(row => row.Languages.Count > 0)
            .ToList();
    }

    private IReadOnlyList<LanguageSplitSlice> BuildGlobalLanguageSplit() =>
        GlobalLanguages.Split(Result.ChatRows.Select(row => row.Summary.Owner), UserColorsPalette.TopColorCount);

    private static void Increment(Dictionary<int, int> counts, int key)
    {
        counts.TryGetValue(key, out int seen);
        counts[key] = seen + 1;
    }
}
