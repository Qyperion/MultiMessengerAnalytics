using ApexCharts;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class WritingAnalysisTabComponent : StatisticsTabBase
{
    // The shouting hints spell StatisticsConstants.Writing.ShoutingUppercaseThreshold (one half) out in words.
    private static string ShoutingMinLength => NumberFormat.Integer(StatisticsConstants.Writing.ShoutingMinMessageLength);

    private DetectedLanguageRows LanguageRows => GetOrCompute(nameof(LanguageRows), () => DetectedLanguageRows.Of(
        Statistics.UsersStatistics.Select(user => new DetectedLanguageColumn(ColumnLanguages(user), user.CountStatistics.TextMessagesCount))));

    protected IReadOnlyList<TableStatItem> LanguageStats => GetOrCompute(nameof(LanguageStats), () => (IReadOnlyList<TableStatItem>)
    [
        .. LanguageRows.Shown.Select(language => TableStatItem.Measure(language, user => LanguageFraction(user, language), NumberFormat.Percent)),
        .. ShownIf(LanguageRows.HasOther, new TableStatItem(
            DetectedLanguageRows.OtherName,
            user => LanguageRows.OtherFraction(ColumnLanguages(user)) is { } other ? NumberFormat.Percent(other) : Placeholder.Missing,
            OtherLanguagesHint)),
    ]);

    private static string OtherLanguagesHint =>
        $"Languages found in under {NumberFormat.UpToOneDecimal(StatisticsDisplayConstants.Languages.MinShownShare * 100)}% of the text " +
        $"or in less than {NumberFormat.Quantity(StatisticsDisplayConstants.Languages.MinShownMessages, "text message")}' worth of it: " +
        "too few to tell from the detector misreading short messages.";

    private double? LanguageFraction(UserMessagesStatistics user, string language) =>
        ColumnLanguages(user).FirstOrDefault(detected => detected.Language == language)?.Fraction;

    private IReadOnlyList<DetectedLang> ColumnLanguages(UserMessagesStatistics user) =>
        user.User is null ? LanguagesOfAll : user.WritingAnalysis.LanguageStatistics.DetectedLanguages;

    private IReadOnlyList<DetectedLang> LanguagesOfAll => GetOrCompute(nameof(LanguagesOfAll), () => MemberLanguages.WeightedByText(
        ComparisonColumns.Participants(Statistics.UsersStatistics)
            .Select(user => (user.WritingAnalysis.LanguageStatistics.DetectedLanguages, user.CountStatistics.TextMessagesCount))));

    protected GroupBreakdown WritingBreakdown => BuildBreakdown(
        nameof(WritingBreakdown),
        rankMetric: user => user.WritingAnalysis.MessagesPattern.SentencesCount,
        columns:
        [
            BreakdownColumn.Sum("Sentences", u => u.WritingAnalysis.MessagesPattern.SentencesCount),
            BreakdownColumn.PerMember("Average sentence length", u => u.WritingAnalysis.MessagesPattern.MeanSentenceLength, NumberFormat.Average,
                SentenceLengthHint),
            BreakdownColumn.PerMember("Commas %", u => u.WritingAnalysis.MessagesPattern.CommasFraction, NumberFormat.Percent, CommasHint),
            BreakdownColumn.PerMember("Shouting messages %", u => u.WritingAnalysis.MessagesPattern.ShoutingMessagesPercentage, NumberFormat.PercentValue),
            BreakdownColumn.PerMember("Multi-punctuation messages %", u => u.WritingAnalysis.MessagesPattern.Fingerprint.MultiPunctuationMessagesPercentage, NumberFormat.PercentValue),
        ]);

    private const string SentenceLengthHint = "Characters per sentence.";

    private const string CommasHint = "Share of characters that are commas.";

    protected RapidFireMessagingAnalysis RapidFire => Statistics.RapidFireMessaging;

    protected IReadOnlyList<RapidFireUserResult> RapidFireRows => GetOrCompute(nameof(RapidFireRows),
        () => InMemberOrder(RapidFire.UsersResults.Where(result => result.RapidFireBurstsCount > 0), result => result.UserId));

    protected string NoRapidFireText => $"No rapid-fire bursts {InChatOrPeriod}.";

    protected IReadOnlyList<string> FingerprintUserNames =>
        GetOrCompute(nameof(FingerprintUserNames), GetFingerprintUserNames);
    protected IReadOnlyList<PunctuationFingerprintViewModel> FingerprintViewModels =>
        GetOrCompute(nameof(FingerprintViewModels), GetFingerprintViewModels);
    protected bool HasFingerprintData => FingerprintViewModels.Count > 0 && FingerprintUserNames.Count > 0;

    protected IReadOnlyList<EndingCharViewModel> EndingCharViewModels =>
        GetOrCompute(nameof(EndingCharViewModels), BuildEndingCharViewModels);
    protected bool HasEndingChars => EndingCharViewModels.Count > 0;

    protected readonly ApexChartOptions<EndingCharViewModel> EndingCharsChartOptions = CreateEndingCharsOptions();

    private static ApexChartOptions<EndingCharViewModel> CreateEndingCharsOptions() =>
        CreateRoundedColumnOptions<EndingCharViewModel>(
            SeriesColorsPalette.WholeConversation, yAxisTitle: "Messages", xAxisTitle: "Last character", columnWidth: "60%");

    private List<EndingCharViewModel> BuildEndingCharViewModels()
    {
        var pattern = AllUsersStatistics.WritingAnalysis.MessagesPattern;
        var endings = pattern.MessageEndings.Select(item => (Label: EndingLabel(item.Ending), item.Count));
        if (pattern.EmojiEndingsCount > 0)
            endings = endings.Append((EmojiEndingLabel, pattern.EmojiEndingsCount));

        return endings
            .GroupBy(item => item.Label)
            .Select(group => new EndingCharViewModel { Label = group.Key, Count = group.Sum(item => item.Count) })
            .OrderByDescending(model => model.Count)
            .Take(StatisticsDisplayConstants.Writing.PunctuationTopCount)
            .ToList();
    }

    private const string EmojiEndingLabel = "(emoji)";

    private static string EndingLabel(string ending) => ending is [var single] && char.IsControl(single) ? "(ctrl)" : ending;

    protected readonly TableStatItem[] TableStats =
    [
        CountStat("Sentences", stats => stats.WritingAnalysis.MessagesPattern.SentencesCount),
        TableStatItem.Measure("Average sentence length", stats => stats.WritingAnalysis.MessagesPattern.MeanSentenceLength,
            NumberFormat.Average, SentenceLengthHint),
        TableStatItem.Measure("Commas %", stats => stats.WritingAnalysis.MessagesPattern.CommasFraction, NumberFormat.Percent,
            CommasHint),
        TableStatItem.Measure("First sentences uppercase %",
            stats => stats.WritingAnalysis.MessagesPattern.FirstSentencesCharsCaseInfo.UppercaseCharsRatio, NumberFormat.Percent,
            "How often a sentence starts with a capital letter — a proxy for following standard capitalization."),
        TableStatItem.Measure("First messages uppercase %",
            stats => stats.WritingAnalysis.MessagesPattern.FirstMessagesCharsCaseInfo.UppercaseCharsRatio, NumberFormat.Percent,
            "How often a message starts with a capital letter."),
    ];

    protected readonly TableStatItem[] MultiPunctuationStats =
    [
        PairStatRows.MultiDots,
        CountStat("Multi-exclamation (!!!)", stats => stats.WritingAnalysis.MessagesPattern.Fingerprint.MultiExclamationCount),
        CountStat("Multi-question (???)", stats => stats.WritingAnalysis.MessagesPattern.Fingerprint.MultiQuestionCount),
        CountStat("Interrobang (?!)", stats => stats.WritingAnalysis.MessagesPattern.Fingerprint.InterrobangCount),
        TableStatItem.Measure("Multi-punctuation messages %",
            stats => stats.WritingAnalysis.MessagesPattern.Fingerprint.MultiPunctuationMessagesPercentage, NumberFormat.PercentValue,
            "Share of messages with text besides links that contain any repeated punctuation run (..., !!!, ???, or ?!)."),
    ];

    protected readonly TableStatItem[] EmphasisStats =
    [
        CountStat("Shouting messages count", stats => stats.WritingAnalysis.MessagesPattern.ShoutingMessagesCount,
            tooltip: $"Messages of {ShoutingMinLength}+ characters where more than half of the letters are uppercase (e.g. “STOP IT”)."),
        TableStatItem.Measure("Shouting messages %", stats => stats.WritingAnalysis.MessagesPattern.ShoutingMessagesPercentage,
            NumberFormat.PercentValue,
            $"Share of messages with text besides links that are shouting ({ShoutingMinLength}+ chars, majority-uppercase letters)."),
        CountStat("Stretching messages count", stats => stats.WritingAnalysis.MessagesPattern.StretchingMessagesCount,
            tooltip: "Messages with a letter repeated 3+ times in a row for emphasis (e.g. “loool”, “hiiii”)."),
        PairStatRows.StretchingShare,
    ];

    protected ApexChartOptions<PunctuationFingerprintViewModel> FingerprintChartOptions =>
        GetOrCompute(nameof(FingerprintChartOptions), CreateFingerprintChartOptions);

    private ApexChartOptions<PunctuationFingerprintViewModel> CreateFingerprintChartOptions()
    {
        var options = CreateChartOptions<PunctuationFingerprintViewModel>(
            ColorsOf(FilterRealUsers(HasPunctuationFingerprint)),
            "% of user's punctuation",
            "Punctuation mark");
        options.Yaxis[0].DecimalsInFloat = 1;
        return UsePercentAxisAndTooltip(UsePunctuationCategoryLabels(options));
    }

    private List<string> GetFingerprintUserNames()
    {
        return FilterRealUsers(HasPunctuationFingerprint)
            .Select(ResolveMemberName)
            .ToList();
    }

    private List<PunctuationFingerprintViewModel> GetFingerprintViewModels()
    {
        var perUser = FilterRealUsers(HasPunctuationFingerprint)
            .ToDictionary(
                ResolveMemberName,
                s => s.WritingAnalysis.MessagesPattern.Fingerprint.PunctuationDistribution);

        if (perUser.Count == 0)
            return [];

        var topMarks = perUser.Values
            .SelectMany(d => d)
            .GroupBy(kvp => kvp.Key)
            .Select(g => new { Mark = g.Key, Total = g.Sum(x => x.Value) })
            .OrderByDescending(x => x.Total)
            .Take(StatisticsDisplayConstants.Writing.FingerprintTopMarksCount)
            .Select(x => x.Mark)
            .ToList();

        return topMarks
            .Select(mark => new PunctuationFingerprintViewModel
            {
                Mark = mark.ToString(),
                PercentageByUser = perUser.ToDictionary(
                    kvp => kvp.Key,
                    kvp => kvp.Value.TryGetValue(mark, out var v) ? v * 100 : 0)
            })
            .ToList();
    }

    private static bool HasPunctuationFingerprint(UserMessagesStatistics stats) =>
        stats.WritingAnalysis.MessagesPattern.Fingerprint.TotalPunctuationCount > 0;

    private static readonly (FormattingKind Kind, string Label)[] FormattingLabels =
    [
        (FormattingKind.Bold, "Bold"),
        (FormattingKind.Italic, "Italic"),
        (FormattingKind.Underline, "Underline"),
        (FormattingKind.Strikethrough, "Strikethrough"),
        (FormattingKind.Spoiler, "Spoiler"),
        (FormattingKind.Code, "Code"),
        (FormattingKind.Quote, "Quote"),
        (FormattingKind.TextLink, "Text link"),
        (FormattingKind.CustomEmoji, "Custom emoji"),
    ];

    private FormattingStatistics ChatFormatting => AllUsersStatistics.Formatting;

    protected bool HasFormatting => Tells(SourceData.Formatting) && ChatFormatting.MessagesWithAnyCount > 0;

    protected string? LeftOutNote => MissingNote(SourceData.Seconds | SourceData.Formatting);

    private IReadOnlyList<(FormattingKind Kind, string Label)> UsedFormatting => GetOrCompute(nameof(UsedFormatting), () =>
        (IReadOnlyList<(FormattingKind Kind, string Label)>)FormattingLabels.Where(entry => ChatFormatting.MessagesWith(entry.Kind) > 0).ToList());

    protected IReadOnlyList<TableStatItem> FormattingRows => GetOrCompute(nameof(FormattingRows), () =>
        (IReadOnlyList<TableStatItem>)
        [
            .. UsedFormatting.Select(entry => Stat(entry.Label,
                s => ShareAndCount(s.Formatting.ShareWith(entry.Kind), s.Formatting.MessagesWith(entry.Kind)),
                magnitude: s => s.Formatting.ShareWith(entry.Kind))),
            Stat("Any formatting",
                s => ShareAndCount(s.Formatting.AnyShare, s.Formatting.MessagesWithAnyCount),
                magnitude: s => s.Formatting.AnyShare),
        ]);

    // Too few text messages for a share leave the count on its own.
    private static string ShareAndCount(double? share, int count) =>
        share is { } value ? $"{NumberFormat.Percent(value)} · {NumberFormat.Integer(count)}" : NumberFormat.Integer(count);

    protected string FormattingNote => IsGroup
        ? "Text messages that carry formatting, by member and by kind."
        : "Text messages with each kind of formatting: the share of the person's text messages, then how many.";

    /// <summary>A group's table counts messages: a share of one member's handful would say little.</summary>
    protected GroupBreakdown FormattingBreakdown => BuildBreakdown(
        nameof(FormattingBreakdown),
        rankMetric: user => user.Formatting.MessagesWithAnyCount,
        columns:
        [
            BreakdownColumn.Sum("Any formatting", u => u.Formatting.MessagesWithAnyCount),
            BreakdownColumn.PerMember("Share of text messages", u => u.Formatting.AnyShare, NumberFormat.Percent),
            .. UsedFormatting.Select(entry => BreakdownColumn.Sum(entry.Label, u => u.Formatting.MessagesWith(entry.Kind))),
        ]);

    protected string FormattingWholeChatLine
    {
        get
        {
            var counts = $"Whole chat: {NumberFormat.Integer(ChatFormatting.MessagesWithAnyCount)} of " +
                $"{NumberFormat.Quantity(ChatFormatting.TextMessagesCount, "text message")} carry formatting";
            return ChatFormatting.AnyShare is { } share ? $"{counts} ({NumberFormat.Percent(share)})." : $"{counts}.";
        }
    }

    /// <summary>A group draws the first rows of its table, in the table's order — a stable sort by messages with
    /// formatting — that have a share in any year; nobody's line stands on fewer formatted messages than a habit needs.</summary>
    private IReadOnlyList<UserMessagesStatistics> FormattingTrendMembers => GetOrCompute(nameof(FormattingTrendMembers), () =>
        IsGroup
            ? UsersStatistics
                .Where(member => member.Formatting.MessagesWithAnyCount > 0
                    && member.Formatting.ByYear.Any(year => year.Share is not null))
                .OrderByDescending(member => member.Formatting.MessagesWithAnyCount)
                .Take(StatisticsDisplayConstants.Writing.FormattingTrendMembers)
                .Where(FormatsEnoughForATrend)
                .ToList()
            : [.. UsersStatistics.Where(FormatsEnoughForATrend)]);

    private static bool FormatsEnoughForATrend(UserMessagesStatistics member) =>
        member.Formatting.MessagesWithAnyCount >= StatisticsDisplayConstants.Writing.MinFormattedMessagesForTrend;

    protected MemberShareChart FormattingYearChart => GetOrCompute(nameof(FormattingYearChart), () => BuildYearlyShareChart(
        FormattingTrendMembers, ChatFormatting.ByYear.Select(year => year.Year), (member, year) => member.Formatting.ShareIn(year)));

    protected bool HasFormattingYearChart => HasSharesInSeveralPeriods(FormattingYearChart);

    // A group's breakdown has a column per kind of formatting: beside the chart its titles break into two lines.
    protected string? FormattingLayoutClass => !HasFormattingYearChart ? null
        : IsGroup ? "formatting-stacked"
        : "two-column-grid";

    protected ApexChartOptions<MemberSharePoint> FormattingYearOptions => GetOrCompute(nameof(FormattingYearOptions), () =>
        BuildYearlyShareOptions(FormattingYearChart, "Text messages with formatting %"));

    protected string FormattingYearNote =>
        "Of each person's text messages that year, the share with any formatting; a year with fewer than " +
        $"{NumberFormat.Integer(StatisticsConstants.TextHabits.MinTextMessagesForShare)} of their text messages is left blank, " +
        $"and a person with fewer than {NumberFormat.Integer(StatisticsDisplayConstants.Writing.MinFormattedMessagesForTrend)} formatted messages is not drawn." +
        DrawnMembersNote(FormattingTrendMembers.Count, "formatted messages");
}

public class PunctuationFingerprintViewModel
{
    public required string Mark { get; set; }
    public IReadOnlyDictionary<string, double> PercentageByUser { get; set; } = new Dictionary<string, double>();
}

public class EndingCharViewModel
{
    public required string Label { get; set; }
    public int Count { get; set; }
}
