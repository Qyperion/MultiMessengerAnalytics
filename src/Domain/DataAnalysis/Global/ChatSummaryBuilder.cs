using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text.WritingAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>Deterministic: no wall-clock reads; freshness stamps belong to the application layer.</summary>
public static class ChatSummaryBuilder
{
    /// <summary>Analyzes the chat and summarizes it from the same per-message facts, so its text is tokenized once.</summary>
    public static ChatSummary Summarize(
        string dialogId, string dialogName, IReadOnlyCollection<Message> messages, IReadOnlyCollection<User> users,
        StatisticsConfiguration configuration, DialogKind dialogKind, string ownerUserId,
        IReadOnlyCollection<ChatMember>? roster = null, IReadOnlyList<string>? participantOrder = null,
        CancellationToken cancellationToken = default)
    {
        var context = DialogAnalysisContext.Build(
            messages, users, configuration, participantOrder, window: null, AnalysisParallelism.For(cancellationToken));
        var analysis = new DialogAnalysisResult(dialogId, dialogName, messages, context, dialogKind, roster, pollParticipants: null, cancellationToken);
        return FromAnalysis(analysis, context, ownerUserId);
    }

    /// <param name="context">The one <paramref name="analysis"/> was built from: its facts and scopes are read here.</param>
    internal static ChatSummary FromAnalysis(DialogAnalysisResult analysis, DialogAnalysisContext context, string ownerUserId)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrEmpty(ownerUserId);

        var allStats = analysis.WholeDialogStatistics;
        var sides = SummarySides.Split(analysis, context, ownerUserId);
        var dayBoundary = analysis.Configuration.DayBoundary;

        var dates = allStats.DateStatistics;
        var streak = LongestStreakOf(dates);
        var highlights = HighlightFigures.Of(analysis.Highlights, ownerUserId);
        var group = GroupFigures(analysis, ownerUserId);

        return WithPerChatFigures(new ChatSummary
        {
            DialogId = analysis.TargetDialogId,
            DialogKind = analysis.DialogKind,
            Name = analysis.TargetDialogName,
            LastMessageId = analysis.LastMessageId,
            SettingsHash = StatisticsSettingsHash.Compute(analysis.Configuration),
            KnownData = analysis.Configuration.KnownData,

            Owner = sides.Owner.Summarize(dayBoundary),
            Others = sides.Others.Summarize(dayBoundary),
            All = sides.All.Summarize(dayBoundary),

            FirstMessageDate = dates.FirstMessageDate,
            LastMessageDate = dates.LastMessageDate,
            ActiveDaysCount = dates.DaysWithMessages,
            OwnerDays = OwnerDaysOf(sides.Owner.Facts, dayBoundary),
            LongestStreakDays = streak.Days,
            LongestStreakStart = streak.Start,
            LongestStreakEnd = streak.End,

            BalanceScore = analysis.Reciprocity.OverallBalanceScore,
            OwnerInitiativeSharePercentage = OwnerInitiativeShare(analysis.InitiativeStatistics, ownerUserId),
            OwnerTurnGapMedian = analysis.ResponseLatency.ResultByUserId
                .GetValueOrDefault(ownerUserId)?.MedianResponse,
            OthersTurnGapMedian = MedianOfReported(sides.Others.Stats
                .Select(stats => analysis.ResponseLatency.ResultByUserId.GetValueOrDefault(stats.MemberId)?.MedianResponse)),
            QuestionRatePercentage = allStats.QuestionStatistics.QuestionsPercentage,
            OwnerPeerStyleSimilarity = ComputeStyleSimilarity(analysis.DialogKind, sides.OwnerStats, sides.Others.Stats),

            BiggestDayDate = highlights.BiggestDayDate,
            BiggestDayMessagesCount = highlights.BiggestDayMessagesCount,
            LongestMessageChars = highlights.LongestMessageChars,
            LongestMessagePreview = highlights.LongestMessagePreview,
            LongestMessageIsOwner = highlights.LongestMessageIsOwner,
            LongestCallSeconds = highlights.LongestCallSeconds,
            MostReactedMessageReactions = highlights.MostReactedMessageReactions,
            MostReactedMessagePreview = highlights.MostReactedMessagePreview,

            ParticipantsCount = group.Participants,
            OwnerMessagesRank = group.Rank,
            GroupGini = group.Gini,
        }, analysis, group.Authors, sides, ownerUserId);
    }

    /// <summary>Figures the sides do not carry: a few of the chat's own, and the authors, shared content and sticker packs
    /// that Global matches across chats.</summary>
    private static ChatSummary WithPerChatFigures(
        ChatSummary summary, DialogAnalysisResult analysis, List<ChatSummaryAuthor> authors, SummarySides sides, string ownerUserId) =>
        summary with
        {
            OwnerVocabularyRichness = sides.OwnerStats?.CountStatistics.VocabularyRichness,
            OthersVocabularyRichness = analysis.DialogKind == DialogKind.Private && sides.Others.Stats is [var partner]
                ? partner.CountStatistics.VocabularyRichness
                : null,
            BurstinessWithinDay = analysis.WholeDialogStatistics.Rhythm.BurstinessWithinDay,
            Authors = authors,
            OwnerForwardSources = analysis.Forwards is null
                ? []
                : SharedContent.OwnerForwardSourcesOf([.. sides.Owner.Facts.Select(fact => fact.Message)], analysis.Users),
            SharedItems = SharedContent.ItemsOf(sides.All.Facts, ownerUserId, tellsForwards: analysis.Forwards is not null),
            OwnerStickerPacks = analysis.Tells(SourceData.StickerPacks) && sides.OwnerStats is { } owner
                ? Global.OwnerStickerPacks.Of(owner.Stickers)
                : [],
        };

    private static (int Days, DateTime? Start, DateTime? End) LongestStreakOf(DateStatistics dates) =>
        dates.MaxPeriodWithMessages is { } streak
            ? (streak.PeriodDuration, streak.StartOfPeriod, streak.EndOfPeriod)
            : (0, null, null);

    private static double? OwnerInitiativeShare(InitiativeStatistics initiatives, string ownerUserId) =>
        initiatives.TotalInitiatives > 0
            ? initiatives.UsersResults
                .FirstOrDefault(result => string.Equals(result.UserId, ownerUserId, StringComparison.Ordinal))
                ?.InitiativesPercentage
            : null;

    private static List<ChatSummaryOwnerDay> OwnerDaysOf(IReadOnlyList<MessageFacts> ownerFacts, DayBoundary dayBoundary) =>
    [
        .. ownerFacts
            .GroupBy(fact => dayBoundary.DayOf(fact.Message.Date))
            .OrderBy(day => day.Key)
            .Select(day => new ChatSummaryOwnerDay
            {
                Day = day.Key,
                FirstMinute = (int)(day.First().Message.Date - dayBoundary.StartOf(day.Key)).TotalMinutes,
                LastMinute = (int)(day.Last().Message.Date - dayBoundary.StartOf(day.Key)).TotalMinutes,
            }),
    ];

    private static (int? Participants, int? Rank, double? Gini, List<ChatSummaryAuthor> Authors) GroupFigures(
        DialogAnalysisResult analysis, string ownerUserId)
    {
        if (analysis.DialogKind != DialogKind.Group)
            return (null, null, null, []);

        var ranked = analysis.ParticipantsStatistics
            .OrderByDescending(stats => stats.CountStatistics.MessagesCount)
            .ThenBy(stats => stats.MemberId, StringComparer.Ordinal)
            .ToList();
        int ownerIndex = ranked.FindIndex(stats => string.Equals(stats.MemberId, ownerUserId, StringComparison.Ordinal));
        return (
            Participants: ranked.Count,
            Rank: ownerIndex >= 0 ? ownerIndex + 1 : null,
            Gini: analysis.ParticipationConcentration.Gini,
            Authors:
            [
                .. ranked.Take(StatisticsConstants.Global.MaxSummaryAuthors).Select(stats => new ChatSummaryAuthor
                {
                    Id = stats.MemberId,
                    Name = stats.User is { } user ? user.FullName : stats.MemberId,
                    MessagesCount = stats.CountStatistics.MessagesCount,
                    IsBot = stats.User is { IsBot: true },
                }),
            ]);
    }

    private sealed record SummarySides(SummarySide Owner, SummarySide Others, SummarySide All)
    {
        public UserMessagesStatistics? OwnerStats => Owner.Stats.Count > 0 ? Owner.Stats[0] : null;

        public static SummarySides Split(DialogAnalysisResult analysis, DialogAnalysisContext context, string ownerUserId)
        {
            bool IsOwner(UserMessagesStatistics stats) => string.Equals(stats.MemberId, ownerUserId, StringComparison.Ordinal);

            return new SummarySides(
                SummarySide.Of([.. analysis.ParticipantsStatistics.Where(IsOwner)], context),
                SummarySide.Of([.. analysis.ParticipantsStatistics.Where(stats => !IsOwner(stats))], context),
                new SummarySide([analysis.WholeDialogStatistics], context.AggregateScope.Facts, context.AggregateScope.Lengths));
        }
    }

    /// <summary>A side of one participant reads what the analysis built for that participant; a side of several pools
    /// their messages, in the order they were written.</summary>
    private sealed record SummarySide(
        IReadOnlyList<UserMessagesStatistics> Stats, IReadOnlyList<MessageFacts> Facts, LengthHistograms Lengths)
    {
        public static SummarySide Of(IReadOnlyList<UserMessagesStatistics> stats, DialogAnalysisContext context)
        {
            if (stats.Count == 1 && ScopeOf(stats[0], context) is { } scope)
                return new SummarySide(stats, scope.Facts, scope.Lengths);

            var members = stats.Select(member => member.MemberId).ToHashSet(StringComparer.Ordinal);
            var facts = context.AggregateScope.Facts.Where(fact => members.Contains(fact.Message.FromId)).ToList();
            return new SummarySide(stats, facts, LengthHistograms.Of([.. facts.Where(fact => fact.IsText)]));
        }

        public ChatSummarySide Summarize(DayBoundary dayBoundary) =>
            ChatSummarySideBuilder.Build(Stats, Facts, Lengths, Languages(), dayBoundary);

        /// <summary>Per-member mixes do not sum, so several members get a fresh detection over their pooled text.</summary>
        private List<DetectedLang> Languages() => Stats.Count switch
        {
            0 => [],
            1 => LanguagesOf(Stats[0].WritingAnalysis.LanguageStatistics),
            _ => LanguagesOf(LanguageStatistics.FromTextFacts([.. Facts.Where(fact => fact.IsText)])),
        };

        private static UserScope? ScopeOf(UserMessagesStatistics stats, DialogAnalysisContext context) =>
            context.UserScopes.FirstOrDefault(scope => string.Equals(scope.User?.Id, stats.MemberId, StringComparison.Ordinal));
    }

    private readonly record struct HighlightFigures(
        DateTime? BiggestDayDate,
        int? BiggestDayMessagesCount,
        int? LongestMessageChars,
        string? LongestMessagePreview,
        bool? LongestMessageIsOwner,
        int? LongestCallSeconds,
        int? MostReactedMessageReactions,
        string? MostReactedMessagePreview)
    {
        public static HighlightFigures Of(HighlightsStatistics highlights, string ownerUserId)
        {
            return new HighlightFigures(
                BiggestDayDate: highlights.BiggestDay?.Date,
                BiggestDayMessagesCount: highlights.BiggestDay?.MessagesCount,
                LongestMessageChars: highlights.LongestMessage?.Chars,
                LongestMessagePreview: highlights.LongestMessage?.TextPreview,
                LongestMessageIsOwner: highlights.LongestMessage is { } longest
                    ? string.Equals(longest.UserId, ownerUserId, StringComparison.Ordinal)
                    : null,
                LongestCallSeconds: highlights.LongestCallSeconds > 0 ? highlights.LongestCallSeconds : null,
                MostReactedMessageReactions: highlights.MostReactedMessage?.ReactionsCount,
                MostReactedMessagePreview: highlights.MostReactedMessage?.TextPreview);
        }
    }

    private static List<DetectedLang> LanguagesOf(LanguageStatistics languages) =>
        languages.DetectedLanguages
            .OrderByDescending(detected => detected.Fraction)
            .ThenBy(detected => detected.Language, StringComparer.Ordinal)
            .Take(StatisticsConstants.Global.TopLanguagesPerSide)
            .ToList();

    private static TimeSpan? MedianOfReported(IEnumerable<TimeSpan?> medians)
    {
        var reported = medians.Where(median => median.HasValue).Select(median => median.GetValueOrDefault()).ToList();
        return reported.Count > 0 ? reported.Median(median => median) : null;
    }

    private static double? ComputeStyleSimilarity(
        DialogKind kind, UserMessagesStatistics? ownerStats, IReadOnlyList<UserMessagesStatistics> otherStats)
    {
        if (kind != DialogKind.Private || ownerStats is null || otherStats.Count != 1)
            return null;

        return StyleSimilarity.Between(ownerStats, otherStats[0])?.Score;
    }
}
