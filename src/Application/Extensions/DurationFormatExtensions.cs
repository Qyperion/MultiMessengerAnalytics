using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Application.Extensions;

public static class DurationFormatExtensions
{
    private const double EstimateSpread = 0.1;
    private const int MinutesPerHour = 60;

    extension(double? minutes)
    {
        public string FormatMinutesAsDuration()
            => minutes is { } value ? DurationFormat.FromMinutes(value) : Placeholder.Missing;
    }

    public const string UnderASecond = "<1s";
    public const string UnderAMinute = "<1m";

    extension(TimeSpan? gap)
    {
        /// <summary>A same-second answer reads "&lt;1s", not a zero.</summary>
        /// <param name="toTheSecond">False where message times are known only to the minute: a gap then reads in whole
        /// minutes, and one under a minute "&lt;1m".</param>
        public string FormatTurnGap(bool toTheSecond)
        {
            if (gap is not { } value)
                return Placeholder.Missing;
            if (!toTheSecond)
                return ToTheMinute(value);

            long seconds = (long)Math.Round(value.TotalSeconds, MidpointRounding.ToEven);
            return seconds == 0 ? UnderASecond : DurationFormat.FromSeconds(seconds);
        }
    }

    extension(TimeSpan span)
    {
        /// <summary>Cut to whole seconds, so a measured span never reads longer than it was.</summary>
        /// <param name="toTheSecond">False where message times are known only to the minute: the span is then cut to
        /// whole minutes, and one under a minute reads "&lt;1m".</param>
        public string FormatSpan(bool toTheSecond) =>
            toTheSecond ? DurationFormat.FromSeconds((long)span.TotalSeconds) : ToTheMinute(span);

        /// <summary>Cut to whole seconds, not rounded like the estimates, and under a second "&lt;1s": a fast cached run
        /// finishes in seconds or less.</summary>
        public string FormatElapsed() =>
            span < TimeSpan.FromSeconds(1) ? UnderASecond : DurationFormat.FromSeconds((long)span.TotalSeconds);
    }

    private static string ToTheMinute(TimeSpan span) =>
        span < TimeSpan.FromMinutes(1) ? UnderAMinute : DurationFormat.FromMinutes(Math.Floor(span.TotalMinutes));

    extension(TimeSpan estimate)
    {
        public string FormatEstimate()
        {
            if (estimate <= TimeSpan.Zero)
                return Placeholder.Missing;
            if (estimate < TimeSpan.FromMinutes(1))
                return UnderAMinute;

            return "~" + DurationFormat.FromMinutes(Math.Ceiling(estimate.TotalMinutes));
        }

        /// <summary>A bound widens when rounding would leave the estimate itself outside the range.</summary>
        public string FormatEstimateRange()
        {
            if (estimate <= TimeSpan.Zero)
                return Placeholder.Missing;

            var upper = estimate * (1 + EstimateSpread);
            if (upper < TimeSpan.FromMinutes(1))
                return "under a minute";

            var step = upper < TimeSpan.FromMinutes(10) ? 1 : 5;
            var minutes = estimate.TotalMinutes;
            var low = Math.Min(RoundTo(minutes * (1 - EstimateSpread), step), Math.Floor(minutes / step) * step);
            var high = Math.Max(RoundTo(upper.TotalMinutes, step), Math.Ceiling(minutes / step) * step);
            high = Math.Max(high, low + step);

            return high < MinutesPerHour
                ? $"{NumberFormat.Integer(low)}–{NumberFormat.Integer(high)} min"
                : $"{ThresholdFormat.Duration(TimeSpan.FromMinutes(low))} – {ThresholdFormat.Duration(TimeSpan.FromMinutes(high))}";
        }
    }

    private static double RoundTo(double minutes, int step) => Math.Round(minutes / step, MidpointRounding.AwayFromZero) * step;
}
