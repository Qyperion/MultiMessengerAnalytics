using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;

using static MultiMessengerAnalytics.Domain.DataAnalysis.StatisticsConstants.Eras;

namespace MultiMessengerAnalytics.Application.Pages.StatisticTabs;

public class ErasTrendsTabComponent : StatisticsTabBase
{
    public enum EraSensitivity
    {
        Fewer,
        Balanced,
        More,
    }

    private static readonly TimeSpan MiddleOfWeek = TimeSpan.FromDays(3.5);

    protected EraSensitivity Sensitivity
    {
        get => CardView(EraSensitivity.Balanced);
        set => KeepCardView(value);
    }

    protected EraDimension SelectedDimension
    {
        get => CardView(EraDimension.Volume) is var kept && ChartDimensions.Contains(kept) ? kept : EraDimension.Volume;
        set => KeepCardView(value);
    }

    protected IReadOnlyList<EraDimension> Dimensions => Statistics.Eras.Dimensions;

    // The switch offers a measure whose chart has a line to draw: an era's level, or two weeks in a row that hold enough
    // to measure. A lone week between gaps draws only a dot, so a measure of such weeks alone would chart scattered dots
    // and no line; the table keeps its column of dashes.
    protected IReadOnlyList<EraDimension> ChartDimensions => GetOrCompute($"{nameof(ChartDimensions)}:{Sensitivity}", () =>
        (IReadOnlyList<EraDimension>)[.. Dimensions.Where(HasLineToDraw)]);

    private bool HasLineToDraw(EraDimension dimension) =>
        Analysis.Eras.Any(era => era.LevelOf(dimension) is not null)
        || Analysis.Periods.Zip(Analysis.Periods.Skip(1)).Any(weeks => weeks.First.ValueOf(dimension) is not null && weeks.Second.ValueOf(dimension) is not null);

    // The days the shown analysis covers, as every other chart counts them: an imported export's end stands for today.
    protected EraAnalysis Analysis => GetOrCompute($"{nameof(Analysis)}:{Sensitivity}", () =>
        Statistics.Eras.Analyze(PenaltyFactorOf(Sensitivity), CoveredDays));

    private static double PenaltyFactorOf(EraSensitivity sensitivity) => sensitivity switch
    {
        EraSensitivity.Fewer => FewerErasPenaltyFactor,
        EraSensitivity.Balanced => BalancedPenaltyFactor,
        EraSensitivity.More => MoreErasPenaltyFactor,
        _ => throw new ArgumentOutOfRangeException(nameof(sensitivity), sensitivity, null),
    };

    protected EraWriter Writer => GetOrCompute(nameof(Writer), () => new EraWriter(
        Statistics.Eras.FirstParticipantId is { } first ? ResolveUserName(first) : string.Empty, TellsSeconds, ShownPeriod.IsAllTime));

    private string InPeriodOrNothing => ShownPeriod.IsAllTime ? string.Empty : $" {ShownPeriod.InPeriod}";

    protected string NoErasText => Analysis.Periods.Count < 2 * MinWeeksInEra
        ? $"The history{InPeriodOrNothing} holds too few whole weeks to cut into eras: that takes at least {NumberFormat.Integer(2 * MinWeeksInEra)}."
        : $"Every message{InPeriodOrNothing} falls in a week begun partway or still running, and eras are cut from whole weeks only.";

    protected const string Reading = "A band is an era, and the dashed stroke is the level the shown measure held through it.";

    protected string ErasHint => HintOf(MetricKey.Era);

    protected string WhatChangedHint => HintOf(MetricKey.EraChange);

    protected string? ColumnHintOf(EraDimension dimension) => Writer.ColumnHintOf(
        dimension,
        ThresholdFormat.Duration(Statistics.Configuration.SessionPauseThreshold),
        ThresholdFormat.Duration(Statistics.Configuration.InitiativeGapThreshold));

    protected string CurrentEraText => EraWriter.CurrentEra(Analysis.Eras[^1], ShownPeriod.ReachesToday);

    private DateOnly LastMessageDay => DateOnly.FromDateTime(Statistics.WholeDialogStatistics.DateStatistics.LastMessageDay);

    // A silence longer than the last twelve months would take most of the width: the chart ends soon after the last
    // message, and the era of the silence runs on in the table.
    private DateTime ChartEnd => LongSilence.AxisEnd(
        Analysis.Eras[0].From, Analysis.Eras[^1].To, LastMessageDay, DateOnly.FromDateTime(CoveredDays.End));

    protected bool EndsChartAtTheLastMessage => ChartEnd < Analysis.Eras[^1].To;

    protected string NoMessagesSinceText => $"No messages since {DateFormat.Day(LastMessageDay)}.";

    protected string ChartEndNote =>
        $"The chart ends soon after the last message; the era itself runs to {(ShownPeriod.ReachesToday ? "today" : "the period's end")}, as the table shows.";

    protected ErasChartModel Chart => GetOrCompute($"{nameof(Chart)}:{Sensitivity}:{SelectedDimension}", BuildChart);

    private ErasChartModel BuildChart()
    {
        var analysis = Analysis;
        var writer = Writer;
        var dimension = SelectedDimension;
        bool isShare = EraWriter.IsShare(dimension);
        double scale = isShare ? 100 : 1;

        var eraOfPeriod = analysis.Eras
            .SelectMany(era => Enumerable.Range(era.FirstPeriod, era.PeriodCount).Select(index => (index, era.Index)))
            .ToDictionary(item => item.index, item => item.Index);

        return new ErasChartModel(
            writer.AxisNameOf(dimension),
            isShare,
            EraWriter.IsCount(dimension),
            analysis.Eras[0].From,
            ChartEnd,
            [
                .. analysis.Periods.Select((period, index) => new ErasChartPoint(
                    period.Start + MiddleOfWeek,
                    period.ValueOf(dimension) * scale,
                    [
                        $"{EraWriter.WeekTitle(period.Start)} · era {NumberFormat.Integer(eraOfPeriod[index] + 1)}",
                        $"{writer.ColumnTitleOf(dimension)}: {writer.Format(dimension, period.ValueOf(dimension))}",
                        .. dimension == EraDimension.Volume ? [] : new[] { NumberFormat.Quantity(period.Messages, "message") },
                    ])),
            ],
            [
                .. analysis.Eras.Select(era => new ErasChartBand(
                    era.From, era.To, NumberFormat.Integer(era.Index + 1), era.LevelOf(dimension) * scale)),
            ]);
    }

    protected IReadOnlyList<EraRow> EraRows => GetOrCompute($"{nameof(EraRows)}:{Sensitivity}", () =>
    {
        var writer = Writer;
        return (IReadOnlyList<EraRow>)
        [
            .. Analysis.Eras.Select(era => new EraRow(
                era.Index + 1,
                EraWriter.PeriodOf(era),
                EraWriter.LengthOf(era),
                Dimensions.ToDictionary(dimension => dimension, dimension => writer.Format(dimension, era.LevelOf(dimension))),
                writer.WhatChanged(era))),
        ];
    });
}
