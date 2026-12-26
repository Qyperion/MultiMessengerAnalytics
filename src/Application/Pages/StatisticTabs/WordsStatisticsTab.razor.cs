using BlazorECharts.Options;
using BlazorECharts.WordCloud;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

using System.Runtime.CompilerServices;

using WordStatRow = System.Collections.Generic.Dictionary<int, MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text.WordElement>;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class WordsStatisticsTabComponent : StatisticsTabBase
{
    protected const int PageSize = StatisticsDisplayConstants.Tables.PageSize;
    protected const int OverflowWordLength = StatisticsDisplayConstants.Words.OverflowWordLength;

    protected static readonly string WordBarFill = HexColor.Parse(UserColorsPalette.Primary).ToRgba(0.16);

    // A pick belongs to the analysis it was made in: GetUserStatistics throws on an id a new dialog lacks, so a new
    // analysis starts at the "All" aggregate.
    private readonly ReferenceCached<DialogAnalysisResult, StrongBox<string?>> _selectedUser = new();

    private StrongBox<string?> SelectedUserPick => _selectedUser.Get(Statistics, _ => new StrongBox<string?>());

    protected string? SelectedUser
    {
        get => SelectedUserPick.Value;
        set => SelectedUserPick.Value = value;
    }

    protected IReadOnlyList<WordStatRow> WordStatRows => WordsByLength.Rows;
    protected IReadOnlyDictionary<int, int> WordLengthMaxCounts => WordsByLength.MaxCounts;

    private (IReadOnlyList<WordStatRow> Rows, IReadOnlyDictionary<int, int> MaxCounts) WordsByLength =>
        GetOrCompute($"{nameof(WordsByLength)}:{SelectedUser}", BuildWordsByLength);

    protected static readonly IReadOnlyList<(int Key, string Title)> MostUsedColumns =
    [
        .. Enumerable.Range(1, OverflowWordLength - 1).Select(length => (length, NumberFormat.Quantity(length, "char"))),
        (OverflowWordLength, $"{NumberFormat.Integer(OverflowWordLength)}+ chars"),
    ];

    protected UserMessagesStatistics SelectedUserStatistics => GetUserStatistics(SelectedUser);

    protected bool SelectedScopeHasText => SelectedUserStatistics.CountStatistics.TextMessagesCount > 0;

    protected string NoTextLine => SelectedUser is null
        ? NoTextMessagesLine
        : $"{ResolveMemberName(SelectedUserStatistics)} wrote no text messages {InChatOrPeriod}.";

    protected string NoSymbolsText => SelectedUser is null
        ? $"No symbols {InChatOrPeriod}."
        : $"{ResolveMemberName(SelectedUserStatistics)} used no symbols {InChatOrPeriod}.";

    protected string NoEmojiText => SelectedUser is null
        ? $"No emoji {InChatOrPeriod}."
        : $"{ResolveMemberName(SelectedUserStatistics)} used no emoji {InChatOrPeriod}.";

    /// <summary>Edited in place by the toolbar, so each of its choices is part of the cloud's key.</summary>
    protected WordCloudSettings CloudSettings { get; } = new();

    protected ChartOptions WordCloudOption => GetOrCompute(
        $"{nameof(WordCloudOption)}:{SelectedUser}:{CloudSettings.MinWordLength}:{CloudSettings.DisplayedWordsCount}:{CloudSettings.Shape}",
        BuildWordCloud);

    protected const int TopCharsEmojisCount = StatisticsDisplayConstants.Words.TopCharsEmojisCount;
    protected const int TopHashtagsCount = StatisticsDisplayConstants.Words.TopHashtagsCount;

    private WordsStatistics SelectedWords => SelectedUserStatistics.WordsStatistics;

    protected IReadOnlyList<SymbolElement> TopChars => GetOrCompute($"{nameof(TopChars)}:{SelectedUser}", () =>
        (IReadOnlyList<SymbolElement>)SelectedWords.CharsCounts.Take(TopCharsEmojisCount).ToList());

    protected IReadOnlyList<EmojiElement> TopEmojis => GetOrCompute($"{nameof(TopEmojis)}:{SelectedUser}", () =>
        (IReadOnlyList<EmojiElement>)SelectedWords.EmojisCounts.Take(TopCharsEmojisCount).ToList());

    protected int MaxCharCount => TopChars.Count > 0 ? TopChars[0].Count : 0;

    protected string EmojiCaption => TopEmojis.Count > 0 && SelectedWords.MessagesWithEmojiPercentage is { } emojiShare
        ? $"in {NumberFormat.PercentValue(emojiShare)} of text messages · {NumberFormat.Integer(SelectedWords.TotalEmojiOccurrences)} total"
        : string.Empty;

    protected IReadOnlyList<HashtagElement> TopHashtags => GetOrCompute($"{nameof(TopHashtags)}:{SelectedUser}", () =>
        (IReadOnlyList<HashtagElement>)SelectedWords.HashtagCounts.Take(TopHashtagsCount).ToList());

    protected string HashtagCaption => TopHashtags.Count == 0
        ? string.Empty
        : $"{NumberFormat.Integer(SelectedWords.DistinctHashtagCount)} distinct · {NumberFormat.Integer(SelectedWords.TotalHashtagOccurrences)} total";

    protected IEnumerable<(string Glyph, int Count)> EmojiChips => TopEmojis.Select(emoji => (emoji.Emoji, emoji.Count));

    protected EmojiVariety ChatEmojiVariety => AllUsersStatistics.EmojiVariety;

    protected bool HasEmojiVariety => ChatEmojiVariety.EffectiveNumber is not null;

    private static readonly string EffectiveEmojiHint = MetricHelp.Hint(MetricKey.EffectiveEmojiNumber);

    private static readonly string TopEmojiShareTitle =
        $"Top {NumberFormat.Integer(StatisticsConstants.EmojiVariety.TopShareCount)} share";

    protected static IReadOnlyList<TableStatItem> EmojiVarietyRows { get; } =
    [
        CountStat("Emoji used", s => s.EmojiVariety.Uses),
        CountStat("Different emoji", s => s.EmojiVariety.Distinct),
        Stat("Effective number",
            s => s.EmojiVariety.EffectiveNumber is { } number ? NumberFormat.Decimal1(number) : Placeholder.Missing,
            tooltip: EffectiveEmojiHint,
            magnitude: s => s.EmojiVariety.EffectiveNumber),
        Stat(TopEmojiShareTitle,
            s => s.EmojiVariety.TopShare is { } share ? NumberFormat.Percent(share) : Placeholder.Missing,
            magnitude: s => s.EmojiVariety.TopShare),
    ];

    protected GroupBreakdown EmojiVarietyBreakdown => BuildBreakdown(
        nameof(EmojiVarietyBreakdown),
        rankMetric: user => user.EmojiVariety.Uses,
        columns:
        [
            BreakdownColumn.Sum("Emoji used", u => u.EmojiVariety.Uses),
            BreakdownColumn.PerMember("Different", u => u.EmojiVariety.Uses > 0 ? u.EmojiVariety.Distinct : null, NumberFormat.Integer),
            BreakdownColumn.PerMember("Effective number", u => u.EmojiVariety.EffectiveNumber, NumberFormat.Decimal1, EffectiveEmojiHint),
            BreakdownColumn.PerMember(TopEmojiShareTitle, u => u.EmojiVariety.TopShare, NumberFormat.Percent),
        ]);

    protected string ChatEmojiVarietyCaption => ChatEmojiVariety is { EffectiveNumber: { } number, TopShare: { } share } variety
        ? $"Whole chat: {NumberFormat.Integer(variety.Uses)} emoji, {NumberFormat.Integer(variety.Distinct)} different, " +
          $"effective number {NumberFormat.Decimal1(number)}, top {NumberFormat.Integer(StatisticsConstants.EmojiVariety.TopShareCount)} " +
          $"{NumberFormat.Percent(share)}."
        : string.Empty;

    protected TextSmileyStatistics ChatTextSmileys => AllUsersStatistics.TextSmileys;

    /// <summary>The tiles beside the picked member's smileys are never that member's.</summary>
    protected string SharesOfWhom => IsPairOfGroupMembers ? "Both members" : "Whole chat";

    protected string ChatSmileyShareText =>
        ChatTextSmileys.MessagesWithSmileyShare is { } share ? NumberFormat.Percent(share) : Placeholder.Missing;

    protected string ChatEmojiShareText =>
        AllUsersStatistics.WordsStatistics.MessagesWithEmojiPercentage is { } share ? NumberFormat.PercentValue(share) : Placeholder.Missing;

    protected static IReadOnlyList<TableStatItem> TextSmileyRows { get; } =
    [
        CountStat("Text messages", s => s.TextSmileys.TextMessagesCount),
        CountStat("With a text smiley", s => s.TextSmileys.MessagesWithSmileyCount),
        Stat("Share",
            s => s.TextSmileys.MessagesWithSmileyShare is { } share ? NumberFormat.Percent(share) : Placeholder.Missing,
            magnitude: s => s.TextSmileys.MessagesWithSmileyShare),
    ];

    protected GroupBreakdown TextSmileyBreakdown => BuildBreakdown(
        nameof(TextSmileyBreakdown),
        rankMetric: user => user.TextSmileys.MessagesWithSmileyCount,
        columns:
        [
            BreakdownColumn.Sum("With a text smiley", u => u.TextSmileys.MessagesWithSmileyCount),
            BreakdownColumn.PerMember("Share", u => u.TextSmileys.MessagesWithSmileyShare, NumberFormat.Percent),
        ]);

    /// <summary>A private chat shows each person's favorites; a row per member of a group would not read, so a group
    /// shows the chat's.</summary>
    protected IReadOnlyList<SmileyChipRow> SmileyChipRows => GetOrCompute(nameof(SmileyChipRows), () =>
        (IReadOnlyList<SmileyChipRow>)(IsGroup
            ? [new SmileyChipRow("Whole chat", ChipsOf(ChatTextSmileys))]
            : [.. UsersStatistics.Select(member => new SmileyChipRow(ResolveMemberName(member), ChipsOf(member.TextSmileys)))]));

    private static IReadOnlyList<(string Glyph, int Count)> ChipsOf(TextSmileyStatistics smileys) =>
        [.. smileys.TopSmileys.Select(smiley => (smiley.Smiley, smiley.Count))];

    /// <summary>A group draws the first rows of its table, in the table's order — a stable sort by messages with a smiley —
    /// that have a share in any year.</summary>
    private IReadOnlyList<UserMessagesStatistics> SmileyTrendMembers => GetOrCompute(nameof(SmileyTrendMembers), () =>
        IsGroup
            ? UsersStatistics
                .Where(member => member.TextSmileys.MessagesWithSmileyCount > 0
                    && member.TextSmileys.ByYear.Any(year => year.Share is not null))
                .OrderByDescending(member => member.TextSmileys.MessagesWithSmileyCount)
                .Take(StatisticsDisplayConstants.Words.SmileyTrendMembers)
                .ToList()
            : UsersStatistics);

    /// <summary>From the first year to the last in which anyone drawn has a share.</summary>
    protected MemberShareChart SmileyYearChart => GetOrCompute(nameof(SmileyYearChart), () => BuildYearlyShareChart(
        SmileyTrendMembers, ChatTextSmileys.ByYear.Select(year => year.Year), (member, year) => member.TextSmileys.ShareIn(year)));

    protected bool HasSmileyYearChart => HasSharesInSeveralPeriods(SmileyYearChart);

    protected ApexCharts.ApexChartOptions<MemberSharePoint> SmileyYearOptions => GetOrCompute(nameof(SmileyYearOptions), () =>
        BuildYearlyShareOptions(SmileyYearChart, "Text messages with a text smiley %"));

    protected string SmileyYearNote =>
        "Of each person's text messages that year, the share with a text smiley; a year with fewer than " +
        $"{NumberFormat.Integer(StatisticsConstants.TextHabits.MinTextMessagesForShare)} of their text messages is left blank." +
        DrawnMembersNote(SmileyTrendMembers.Count, "text smileys");

    private ChartOptions BuildWordCloud()
    {
        WordCloudDataItem[] wordCloudData = ShownWords(SelectedUserStatistics)
            .Where(wc => wc.Word.Length >= CloudSettings.MinWordLength)
            .Take(CloudSettings.DisplayedWordsCount)
            .Select(wc => WordCloudChart.Word(wc.Word, wc.Count))
            .ToArray();

        return WordCloudChart.Options(wordCloudData, CloudSettings.Shape);
    }

    private (IReadOnlyList<WordStatRow> Rows, IReadOnlyDictionary<int, int> MaxCounts) BuildWordsByLength()
    {
        var buckets = ShownWords(SelectedUserStatistics)
            .GroupBy(w => BucketKey(w.Word.Length))
            .OrderBy(g => g.Key)
            .Select(g => (Key: g.Key, Words: g.OrderByDescending(w => w.Count).ToArray()))
            .ToList();

        var rowsCount = buckets.Count == 0 ? 0 : Math.Min(buckets.Max(b => b.Words.Length), StatisticsDisplayConstants.Words.WordsByLengthMaxRows);

        var rows = Enumerable.Range(0, rowsCount)
            .Select(i => buckets.Where(b => b.Words.Length > i).ToDictionary(b => b.Key, b => b.Words[i]))
            .ToList();

        return (rows, buckets.ToDictionary(b => b.Key, b => b.Words[0].Count));
    }

    private static int BucketKey(int wordLength) => Math.Min(wordLength, OverflowWordLength);

    private IEnumerable<WordElement> ShownWords(UserMessagesStatistics user) =>
        user.WordsStatistics.WordsCounts.WhereShown(ShowCommonWords, CommonWords);
}
