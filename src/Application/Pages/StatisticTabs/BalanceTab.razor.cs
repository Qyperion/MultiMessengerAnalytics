using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using System.Globalization;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class BalanceTabComponent : StatisticsTabBase
{
    protected ReciprocityStatistics Reciprocity => Statistics.Reciprocity;

    protected bool HasData => Reciprocity.YearlyShares.Count > 0;
    private bool HasTrend => FilledMonths.Count(month => month.Point is not null) > 1;

    /// <summary>Null outside a conversation's statistics page.</summary>
    [CascadingParameter(Name = CascadeNames.StatTabLinks)]
    public StatTabLinks? TabLinks { get; set; }

    /// <summary>Trends draws a conversation's shares over time; a pair of a group's members has its own only here.</summary>
    protected StatTabLink? ShareTrendLink => HasTrend && !IsPairOfGroupMembers
        ? TabLinks?.To(DialogStatTabKeys.TrendsTabKey, DialogStatTabKeys.RelationshipTrendsTabKey)
        : null;

    protected bool ShowsShareChart => !IsGroup && IsPairOfGroupMembers && HasTrend;

    /// <summary>Null in a group where one member alone wrote: a share of everything is neither even nor uneven.</summary>
    protected double? BalancePercent => OnlyAuthor is null ? Reciprocity.OverallBalanceScore * 100 : null;

    private UserMessagesStatistics? OnlyAuthor => IsGroup && UsersStatistics is [var only] ? only : null;

    protected string? OnlyAuthorText => OnlyAuthor is { } only
        ? $"Only {ResolveMemberName(only)} wrote {InChatOrPeriod}, so there are no shares to compare."
        : null;

    protected string ScoreHint => HintOf(IsGroup ? MetricKey.ContributionEvenness : MetricKey.BalanceScore);

    protected IReadOnlyList<HeadlineFigure> HeadlineFigures => GetOrCompute(nameof(HeadlineFigures), () =>
    {
        var figures = IsGroup ? BuildGroupShareFigures() : BuildPrivateShareFigures();
        if (ReciprocityStatistics.EvennessRange(Reciprocity.YearlyShares.Where(year => ShownPeriod.HoldsADayOf(year.Year))) is var (mostEven, leastEven))
        {
            string evenYearHint = HintOf(IsGroup ? MetricKey.ContributionEvenYear : MetricKey.EvenYear);
            figures.Add(new HeadlineFigure("Most even year", mostEven.Year.ToString(CultureInfo.InvariantCulture), YearCaption(mostEven), evenYearHint));
            figures.Add(new HeadlineFigure("Least even year", leastEven.Year.ToString(CultureInfo.InvariantCulture), YearCaption(leastEven), evenYearHint));
        }

        return (IReadOnlyList<HeadlineFigure>)figures;
    });

    private int AttributableMessages => Reciprocity.YearlyShares.Sum(year => year.TotalMessages);

    private List<HeadlineFigure> BuildPrivateShareFigures()
    {
        int total = AttributableMessages;
        return UsersStatistics
            .Select(user =>
            {
                double share = Reciprocity.OverallSharePercentByUserId.GetValueOrDefault(ResolveMemberId(user));
                return new HeadlineFigure(
                    $"Share · {ResolveMemberName(user)}",
                    NumberFormat.PercentValue(share),
                    $"{NumberFormat.Integer(share / 100 * total)} of {NumberFormat.Quantity(total, "message")}");
            })
            .ToList();
    }

    private List<HeadlineFigure> BuildGroupShareFigures()
    {
        var ranked = Reciprocity.OverallSharePercentByUserId.OrderByDescending(share => share.Value).ToList();
        if (ranked.Count == 0)
            return [];

        var figures = new List<HeadlineFigure>
        {
            new("Busiest member", NumberFormat.PercentValue(ranked[0].Value), ResolveUserName(ranked[0].Key)),
        };
        if (ranked.Count > TopMembersTogether)
        {
            figures.Add(new HeadlineFigure(
                $"Top {TopMembersTogether} members",
                NumberFormat.PercentValue(ranked.Take(TopMembersTogether).Sum(share => share.Value)),
                "of all messages"));
        }

        return figures;
    }

    private const int TopMembersTogether = 3;

    // A group's share is tied to the year's total so the count does not read as the busiest member's own.
    private string YearCaption(YearlyShare year)
    {
        string messages = NumberFormat.Quantity(year.TotalMessages, "message");
        if (IsGroup)
            return $"busiest member {NumberFormat.PercentValue(year.SharePercentByUserId.Values.DefaultIfEmpty(0).Max())} of {messages}";

        string shares = string.Join(" / ", UsersStatistics.Select(user =>
            NumberFormat.PercentValue(year.SharePercentByUserId.GetValueOrDefault(ResolveMemberId(user)))));
        return $"{shares} · {messages}";
    }

    protected MemberShareChart ShareChart => GetOrCompute(nameof(ShareChart), () =>
        BuildMonthlyShareChart(FilledMonths, month => month.SharePercentByUserId));

    protected string ShareCursorGroup { get; } = NewCursorGroup();

    protected readonly ApexChartOptions<MemberSharePoint> ShareChartOptions = CreatePercentChartOptions<MemberSharePoint>([], "Share %");

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        ShareChartOptions.Colors = [.. SeriesColors];
        UseSparsePeriodLabels(ShareChartOptions, SharePeriods.Count, ActivityChartGrouping.Month);
        FadeLowVolumePeriods(ShareChartOptions, SharePeriods, StatisticsDisplayConstants.Trends.LowVolumeMessagesThreshold);
        ShareCursor(ShareChartOptions, ShareCursorGroup);
        MarkPartialPeriods(ShareChartOptions, SharePartialPeriods);
    }

    private IReadOnlyList<(DateTime Month, BalanceTrendPeriod? Point)> FilledMonths =>
        GetOrCompute(nameof(FilledMonths), () => MonthAxis.Trim(
            Trends.Balance[TrendPeriodGrouping.Month],
            month => month.PeriodStart,
            month => month.TotalMessages > 0));

    protected PartialPeriodMarks SharePartialPeriods => GetOrCompute(nameof(SharePartialPeriods), () =>
        MonthlyPartialPeriods(FilledMonths.Select(month => month.Month)));

    protected IReadOnlyList<PeriodVolume> SharePeriods => GetOrCompute(nameof(SharePeriods), () =>
        (IReadOnlyList<PeriodVolume>)FilledMonths
            .Select(month => new PeriodVolume(PeriodLabel.Month(month.Month), month.Point?.TotalMessages ?? 0))
            .ToList());

    protected static readonly string ParetoCaption = Pareto.Reading("member", "the conversation");

    private ParticipationConcentrationStatistics Concentration => Statistics.ParticipationConcentration;

    protected string GiniText => OnlyAuthor is null ? NumberFormat.Decimal2(Concentration.Gini) : Placeholder.Missing;

    /// <summary>Every member who posted, not only the top ones; a member past the palette is drawn neutral.</summary>
    protected Pareto ContributionPareto => GetOrCompute(nameof(ContributionPareto), () => Pareto.Of(
        RankedMembers($"{nameof(ContributionPareto)}:items", member => new ParetoItem(
            member.Name, member.Messages, ColorOfMember(ResolveMemberId(member.Statistics))))));

    protected string MajorityLabel => ContributionPareto.MajorityLabel("member", "writes", "write");
}
