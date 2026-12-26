namespace MultiMessengerAnalytics.Application.Charting;

/// <summary>A wall-clock moment as a time axis's value: milliseconds from the Unix epoch, as if the clock read UTC. A chart
/// that reads its axis back as UTC then shows the moment's own date and hour, and no zone of the browser moves a date across
/// midnight.</summary>
public static class ChartTime
{
    public static double AxisMs(DateTime moment) => (moment - DateTime.UnixEpoch).TotalMilliseconds;

    /// <summary>Exact to the tick, for ApexCharts, whose values are decimals.</summary>
    public static decimal ExactAxisMs(DateTime moment) =>
        (moment.Ticks - DateTime.UnixEpoch.Ticks) / (decimal)TimeSpan.TicksPerMillisecond;
}
