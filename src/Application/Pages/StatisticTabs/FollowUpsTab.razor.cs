using ApexCharts;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class FollowUpsTabComponent : StatisticsTabBase
{
    protected FollowUpStatistics FollowUps => Statistics.FollowUps;

    protected static string MinGap => ThresholdFormat.Duration(StatisticsConstants.FollowUps.MinGap);

    protected static string SilenceDays => NumberFormat.Quantity(StatisticsConstants.FollowUps.SilenceMinDays, "day");

    protected static string RewritesTitle =>
        $"Wrote again after {NumberFormat.Integer(StatisticsConstants.FollowUps.SilenceMinDays)}+ days";

    protected string FollowUpHint => HintOf(MetricKey.FollowUp);

    protected static string? FollowUpSettingsHref => SettingsHrefOf(MetricKey.FollowUp);

    protected string MostInTurnHint => HintOf(MetricKey.MostFollowUpsInTurn);

    protected string RewritesHint => HintOf(MetricKey.WroteAgainAfterSilence);

    protected const string TurnShareHint = "A turn is a run of one person's messages with nobody else writing between them. " +
        "The share of a person's turns that hold at least one follow-up.";

    protected const string TypicalWaitHint =
        "The median pause before a follow-up: half of the person's follow-ups came sooner, half later.";

    protected const string LongestWaitTitle = "Longest wait before writing again (days)";

    protected const string LongestWaitHint =
        "The most days without a message after which the same person wrote again, with nobody else writing in between. " +
        "Days are counted as Time → Date statistics counts a silence.";

    protected string NoResultsText =>
        $"Nobody wrote twice in a row {MinGap} or more apart on the same day {InChatOrPeriod}.";

    protected bool HasResults => FollowUps.UsersResults.Any(HasFollowUpOrReturn);

    private static bool HasFollowUpOrReturn(FollowUpUserResult result) =>
        result.FollowUpsCount > 0 || result.RewritesAfterSilenceCount > 0;

    protected int TotalFollowUps => FollowUps.UsersResults.Sum(result => result.FollowUpsCount);

    protected int TotalRewrites => FollowUps.UsersResults.Sum(result => result.RewritesAfterSilenceCount);

    private IReadOnlyList<FollowUpUserResult> MostInTurnHolders => GetOrCompute(nameof(MostInTurnHolders), () =>
    {
        int most = FollowUps.UsersResults.Select(result => result.MostFollowUpsInTurn).DefaultIfEmpty().Max();
        return most == 0
            ? []
            : (IReadOnlyList<FollowUpUserResult>)FollowUps.UsersResults.Where(result => result.MostFollowUpsInTurn == most).ToList();
    });

    protected string MostInTurnValue =>
        MostInTurnHolders is [var holder, ..] ? NumberFormat.Integer(holder.MostFollowUpsInTurn) : Placeholder.Missing;

    protected string? MostInTurnUnit =>
        MostInTurnHolders is [var holder, ..] ? NumberFormat.Noun(holder.MostFollowUpsInTurn, "follow-up") : null;

    protected string? MostInTurnCaption => MostInTurnHolders switch
    {
        [] => null,
        [var only] => $"by {NameOf(only)}",
        [var first, var second] => $"by {NameOf(first)} and {NameOf(second)}",
        var holders => $"by {NumberFormat.Quantity(holders.Count, ParticipantNoun.ToLowerInvariant())}",
    };

    protected IReadOnlyList<FollowUpUserResult> RankedUsers => GetOrCompute(nameof(RankedUsers), () =>
        IsGroup
            ? FollowUps.UsersResults
                .Where(HasFollowUpOrReturn)
                .OrderByDescending(result => result.FollowUpsCount)
                .ThenByDescending(result => result.RewritesAfterSilenceCount)
                .ToList()
            : FollowUps.UsersResults);

    protected string NameOf(FollowUpUserResult result) => MemberDisplayName.OfResult(result.Username, result.UserId);

    protected string TypicalWaitOf(FollowUpUserResult result) =>
        result.MedianFollowUpGap is { } gap ? FormatGap(gap) : Placeholder.Missing;

    private IReadOnlyList<FollowUpYear> ShownYears => ShownPeriod.StepsOf(FollowUps.Years, YearStart);

    /// <summary>A private chat gets a bar per person; a group's one bar of every member's turns, since a bar per member
    /// would not read.</summary>
    protected MemberShareChart YearShareChart => GetOrCompute(nameof(YearShareChart), () =>
    {
        List<(string Name, IReadOnlyList<string> UserIds)> bars = IsGroup
            ? [($"All {ParticipantNoun.ToLowerInvariant()}s", [.. FollowUps.UsersResults.Select(result => result.UserId)])]
            : [.. SeriesMembers.Select(member => (ResolveMemberName(member), (IReadOnlyList<string>)[ResolveMemberId(member)]))];
        IReadOnlyList<string> colors = IsGroup ? [SeriesColorsPalette.WholeConversation] : SeriesColors;

        var series = bars
            .Select(bar => new MemberShareSeries(bar.Name,
            [
                .. ShownYears.Select(year => new MemberSharePoint(
                    YearLabel(year),
                    year.TurnsWithFollowUpPercentage(bar.UserIds))),
            ]))
            .ToList();
        return new MemberShareChart(series, colors);
    });

    protected bool HasYearShareChart => HasSharesInSeveralPeriods(YearShareChart);

    protected string YearShareNote => IsGroup
        ? $"Of the {ParticipantNoun.ToLowerInvariant()}s' turns that year, the share holding at least one follow-up; a year with " +
            $"fewer than {NumberFormat.Integer(StatisticsConstants.FollowUps.MinTurnsPerYear)} turns is left blank."
        : "Of each person's turns that year, the share holding at least one follow-up; a year with fewer than " +
            $"{NumberFormat.Integer(StatisticsConstants.FollowUps.MinTurnsPerYear)} of their turns is left blank.";

    protected ApexChartOptions<MemberSharePoint> YearShareOptions => GetOrCompute(nameof(YearShareOptions), () =>
    {
        var options = CreateChartOptions<MemberSharePoint>(
            [.. YearShareChart.Colors], yAxisTitle: "Turns with a follow-up %", xAxisTitle: "Year");
        UseLabelsAboveColumns(options);
        (options.DataLabels ??= new DataLabels()).Formatter = ApexFormatterJs.PercentFixedFloored(1);
        MarkPartialPeriods(options, YearSharePartialPeriods);
        return WithOneDecimalShareTooltip(options);
    });

    protected PartialPeriodMarks YearSharePartialPeriods => GetOrCompute(nameof(YearSharePartialPeriods), () =>
        YearlyPartialPeriods(ShownYears.Select(year => year.Year)));

    private static DateTime YearStart(FollowUpYear year) => new(year.Year, 1, 1);

    private static string YearLabel(FollowUpYear year) => PeriodLabel.Format(YearStart(year), ActivityChartGrouping.Year);

    protected IReadOnlyList<FollowUpRunRow> RunRows => GetOrCompute(nameof(RunRows), () =>
        (IReadOnlyList<FollowUpRunRow>)FollowUps.MostFollowUpRuns
            .Select((run, index) => new FollowUpRunRow(
                index + 1,
                run.UserId,
                ResolveUserName(run.UserId),
                DayLabel(run.Start),
                run.FollowUpsCount,
                ContextAt(run.FirstMessageId, $"{NumberFormat.Quantity(run.FollowUpsCount, "follow-up")} in one turn")))
            .ToList());

    protected IReadOnlyList<RewriteRow> RewriteRows => GetOrCompute(nameof(RewriteRows), () =>
        (IReadOnlyList<RewriteRow>)FollowUps.LongestRewrites
            .Select((rewrite, index) => new RewriteRow(
                index + 1,
                rewrite.UserId,
                ResolveUserName(rewrite.UserId),
                DateFormat.Day(DayOf(rewrite.SilenceStart).AddDays(1)),
                DayLabel(rewrite.ReturnDate),
                rewrite.SilenceDays,
                ContextAt(rewrite.ReturnMessageId, $"Wrote again after {NumberFormat.Quantity(rewrite.SilenceDays, "day")}")))
            .ToList());
}

public sealed record FollowUpRunRow(int Rank, string UserId, string Name, string Day, int FollowUps, ConversationTarget? Target);

public sealed record RewriteRow(
    int Rank, string UserId, string Name, string SilentSince, string WroteAgain, int Days, ConversationTarget? Target);
