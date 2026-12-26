namespace MultiMessengerAnalytics.Application.Charting;

/// <summary>The ends and steps of a value axis, worked out from the values alone; <see cref="ApexChartOptionsFactory"/>
/// puts them on a chart.</summary>
public static class ValueAxisMath
{
    /// <summary>Null past <see cref="WholeNumberValueAxisMaxSpan"/>, where ApexCharts' steps are whole.</summary>
    public static WholeNumberValueAxis? WholeNumberAxis(IEnumerable<double> values, bool labelsAboveColumns)
    {
        var list = values.ToList();
        if (list.Count == 0 || list.Any(value => !double.IsFinite(value) || value % 1 != 0))
            return null;

        int min = (int)Math.Min(0, list.Min());
        int max = (int)Math.Max(0, list.Max());
        if (max == min || max - min > WholeNumberValueAxisMaxSpan)
            return null;

        return new WholeNumberValueAxis(min, labelsAboveColumns && max > 0 ? max + 1 : max);
    }

    public static RoundValueAxis? RoundFractionalAxis(IEnumerable<double> values)
    {
        var finite = values.Where(double.IsFinite).ToList();
        if (finite.Count == 0 || finite.Any(value => value < 0))
            return null;

        double max = finite.Max();
        if (max <= 0 || max >= RoundAxisMaxValue)
            return null;

        for (int exponent = (int)Math.Floor(Math.Log10(max / RoundAxisSteps)); ; exponent++)
        {
            foreach (var (mantissa, extraDecimals) in RoundStepMantissas)
            {
                double step = mantissa * Math.Pow(10, exponent);
                if (step * RoundAxisSteps < max * (1 - RoundAxisTolerance))
                    continue;

                int decimals = Math.Max(0, extraDecimals - exponent);
                return new RoundValueAxis(Math.Round(step * RoundAxisSteps, decimals, MidpointRounding.ToEven), RoundAxisSteps, decimals);
            }
        }
    }

    /// <summary>At most <see cref="DurationAxisMaxSteps"/> steps of a round span of time (30 s, 1 m, 5 m, 1 h…) from zero,
    /// in the values' own unit.</summary>
    public static RoundValueAxis? RoundDurationAxis(IEnumerable<double> values, int secondsPerUnit)
    {
        var finite = values.Where(double.IsFinite).ToList();
        if (finite.Count == 0 || finite.Any(value => value < 0))
            return null;

        double highestSeconds = finite.Max() * secondsPerUnit;
        if (highestSeconds <= 0)
            return null;

        int step = DurationStepsInSeconds
            .Where(seconds => seconds >= secondsPerUnit)
            .FirstOrDefault(seconds => StepsToReach(highestSeconds, seconds) <= DurationAxisMaxSteps, DurationStepsInSeconds[^1]);
        int steps = StepsToReach(highestSeconds, step);
        return new RoundValueAxis((double)steps * step / secondsPerUnit, steps, Decimals: 0);
    }

    private static int StepsToReach(double highest, double step) =>
        Math.Max(1, (int)Math.Ceiling(highest / step - RoundAxisTolerance));

    /// <summary>Four or five whole round steps from zero, whichever ends closer above the highest count; five on a tie.
    /// A second axis of 0–100 % split into as many steps then ticks at round shares too.</summary>
    public static RoundValueAxis RoundCountAxis(double highest) =>
        CountAxisSteps.Select(steps => RoundCountAxis(highest, steps)).MinBy(axis => axis.Max);

    /// <summary>Two count axes of one plot share its grid lines, so both take the same number of round steps: four or
    /// five, whichever leaves less room above the two highest counts together; five on a tie.</summary>
    public static (RoundValueAxis First, RoundValueAxis Second) RoundCountAxes(double highestFirst, double highestSecond) =>
        CountAxisSteps
            .Select(steps => (First: RoundCountAxis(highestFirst, steps), Second: RoundCountAxis(highestSecond, steps)))
            .MinBy(axes => axes.First.Max / Math.Max(1, highestFirst) + axes.Second.Max / Math.Max(1, highestSecond));

    public static RoundValueAxis? OutlierAxisCap(IEnumerable<double> values)
    {
        var sorted = values.Where(double.IsFinite).Order().ToList();
        if (sorted.Count < OutlierCapMinValues)
            return null;

        double percentile = sorted[(int)Math.Floor(OutlierPercentile * (sorted.Count - 1))];
        if (percentile <= 0)
            return null;

        var cap = RoundCapAxis(percentile);
        return sorted[^1] >= cap.Max * OutlierCapMinRatio ? cap : null;
    }

    /// <summary>The top of an axis drawn for the periods of enough messages: a faded period of a handful can rise
    /// far above them and squash them to the floor. Null while none does, or no period has enough messages.</summary>
    public static RoundValueAxis? FullPeriodsAxisCap(IEnumerable<(double Value, bool Faded)> values)
    {
        var finite = values.Where(value => double.IsFinite(value.Value)).ToList();
        double highest = finite.Where(value => !value.Faded).Select(value => value.Value).DefaultIfEmpty(0).Max();
        if (highest <= 0)
            return null;

        var cap = RoundCapAxis(highest);
        return finite.Any(value => value.Faded && value.Value > cap.Max) ? cap : null;
    }

    private static RoundValueAxis RoundCountAxis(double highest, int steps) =>
        new(RoundCountStep(Math.Max(1, highest) / steps) * steps, steps, Decimals: 0);

    private static double RoundCountStep(double least)
    {
        for (int exponent = Math.Max(0, (int)Math.Floor(Math.Log10(least))); ; exponent++)
        {
            foreach (double mantissa in RoundCountStepMantissas)
            {
                double step = mantissa * Math.Pow(10, exponent);
                if (step % 1 == 0 && step >= least * (1 - RoundAxisTolerance))
                    return step;
            }
        }
    }

    /// <summary>The finest steps of 1, 2 or 5 × 10ⁿ that reach the value in <see cref="CapAxisMaxSteps"/> or fewer: an axis
    /// that leaves higher values out ends close above it, on a round tick.</summary>
    private static RoundValueAxis RoundCapAxis(double highest)
    {
        for (int exponent = (int)Math.Floor(Math.Log10(highest / CapAxisMaxSteps)); ; exponent++)
        {
            foreach (int mantissa in CapStepMantissas)
            {
                double step = mantissa * Math.Pow(10, exponent);
                int steps = StepsToReach(highest, step);
                if (steps > CapAxisMaxSteps)
                    continue;

                int decimals = Math.Max(0, -exponent);
                return new RoundValueAxis(Math.Round(steps * step, decimals, MidpointRounding.ToEven), steps, decimals);
            }
        }
    }

    private const int CapAxisMaxSteps = 7;

    private static readonly int[] CapStepMantissas = [1, 2, 5];

    private const double OutlierPercentile = 0.95;
    private const int OutlierCapMinValues = 10;
    private const double OutlierCapMinRatio = 2;

    private const int WholeNumberValueAxisMaxSpan = 5;

    private const int RoundAxisSteps = 5;

    private const int DurationAxisMaxSteps = 6;

    private static readonly int[] DurationStepsInSeconds =
        [1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 900, 1800, 3600, 7200, 10800, 21600, 43200, 86400, 172800, 604800];

    /// <summary>From here ApexCharts' steps are whole; five round steps could leave half the plot empty.</summary>
    private const double RoundAxisMaxValue = 5;

    // Five first: MinBy keeps the first of equal maxima.
    private static readonly int[] CountAxisSteps = [5, 4];

    private static readonly double[] RoundCountStepMantissas = [1, 2, 2.5, 3, 4, 5];

    private static readonly (double Mantissa, int ExtraDecimals)[] RoundStepMantissas = [(1, 0), (2, 0), (2.5, 1), (5, 0)];

    // Five steps of 0.05 land on 0.25000000000000006, which must still count as reaching 0.25.
    private const double RoundAxisTolerance = 1e-9;
}
