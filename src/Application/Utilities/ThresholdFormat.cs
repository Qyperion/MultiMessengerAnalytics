using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Application.Utilities;

public static class ThresholdFormat
{
    private const int MinutesPerHour = 60;

    public static string Duration(TimeSpan threshold)
    {
        var totalMinutes = (long)Math.Round(threshold.TotalMinutes, MidpointRounding.ToEven);
        var hours = totalMinutes / MinutesPerHour;
        var minutes = totalMinutes % MinutesPerHour;

        return (hours, minutes) switch
        {
            (0, _) => $"{NumberFormat.Integer(minutes)} min",
            (_, 0) => $"{NumberFormat.Integer(hours)} h",
            _ => $"{NumberFormat.Integer(hours)} h {NumberFormat.Integer(minutes)} min",
        };
    }

    public static string DayStart(DayBoundary boundary) => ClockFormat.Hour(boundary.StartHour);

    public static string MicroUnder(StatisticsConfiguration configuration) =>
        $"<{NumberFormat.Integer(configuration.MicroMessageMaxLength)} chars";

    public static string LongFrom(StatisticsConfiguration configuration) =>
        $"≥{NumberFormat.Integer(configuration.LongMessageMinLength)} chars";
}
