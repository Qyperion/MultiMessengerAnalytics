using ApexCharts;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

namespace MultiMessengerAnalytics.Application.Charting;

public static partial class ApexChartOptionsFactory
{
    public static void UseSparsePeriodLabels<TViewModel>(
        ApexChartOptions<TViewModel> options, int pointCount, ActivityChartGrouping granularity, bool halfWidth = false)
        where TViewModel : class
    {
        ApplyLabelStep(options, pointCount, PeriodLabelStep(pointCount, granularity, MaxPeriodLabels(halfWidth)));
        UseToolbar(options, zoom: pointCount >= ZoomablePeriodCount);
    }

    public static void UseSparsePeriodLabels<TViewModel>(
        ApexChartOptions<TViewModel> options, int pointCount, TrendPeriodGrouping granularity)
        where TViewModel : class =>
        UseSparsePeriodLabels(options, pointCount, ToActivityGrouping(granularity));

    public static void UseSparseCategoryLabels<TViewModel>(ApexChartOptions<TViewModel> options, int pointCount, int maxLabels)
        where TViewModel : class =>
        ApplyLabelStep(options, pointCount, PeriodLabelStep(pointCount, granularity: null, maxLabels));

    public static int PeriodLabelStep(int pointCount, ActivityChartGrouping? granularity, int maxLabels)
    {
        if (pointCount <= maxLabels)
            return 1;

        foreach (int step in granularity is { } known ? RoundPeriodSteps(known) : [])
            if (LabelCount(pointCount, step) <= maxLabels)
                return step;

        return (int)Math.Ceiling((double)pointCount / maxLabels);
    }

    public static int LabelCount(int pointCount, int step) => (pointCount + step - 1) / step;

    /// <summary>ApexCharts keeps category label <c>i</c> when <c>i % round(n / (tickAmount + 1)) == 0</c>. A fractional
    /// amount makes that modulus exactly <paramref name="step"/>, which no whole amount does for most point counts.</summary>
    public static double? PeriodTickAmount(int pointCount, int step) => step > 1 ? (double)pointCount / step - 1 : null;

    public const int MaxPeriodLabelsFullWidth = 14;
    public const int MaxPeriodLabelsHalfWidth = 7;

    public const int ZoomablePeriodCount = MaxPeriodLabelsFullWidth + 1;

    private static int MaxPeriodLabels(bool halfWidth) => halfWidth ? MaxPeriodLabelsHalfWidth : MaxPeriodLabelsFullWidth;

    private static void ApplyLabelStep<TViewModel>(ApexChartOptions<TViewModel> options, int pointCount, int step)
        where TViewModel : class
    {
        options.Xaxis ??= new XAxis();
        options.Xaxis.Labels ??= new XAxisLabels();
        // ApexCharts decides to tilt by measuring every label, the ones tickAmount hides included.
        options.Xaxis.Labels.Rotate = 0;
        options.Xaxis.TickAmount = PeriodTickAmount(pointCount, step);
    }

    /// <summary>Multiples that keep every label on the same weekday, month of the year or quarter.</summary>
    private static int[] RoundPeriodSteps(ActivityChartGrouping granularity) => granularity switch
    {
        ActivityChartGrouping.Day => [2, 7, 14, 28, 91, 182, 364],
        ActivityChartGrouping.Week => [2, 4, 13, 26, 52, 104],
        ActivityChartGrouping.Month => [2, 3, 6, 12, 24, 60, 120],
        ActivityChartGrouping.Quarter => [2, 4, 8, 20, 40],
        ActivityChartGrouping.Year => [2, 5, 10, 20, 50],
        _ => [],
    };

    public static ActivityChartGrouping ToActivityGrouping(TrendPeriodGrouping granularity) => granularity switch
    {
        TrendPeriodGrouping.Month => ActivityChartGrouping.Month,
        TrendPeriodGrouping.Quarter => ActivityChartGrouping.Quarter,
        TrendPeriodGrouping.Year => ActivityChartGrouping.Year,
        _ => throw new ArgumentOutOfRangeException(nameof(granularity)),
    };
}
