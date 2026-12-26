using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

namespace MultiMessengerAnalytics.Application.Models;

public static class RhythmText
{
    public static readonly string LongBreaksHint =
        $"Breaks of at least {NumberFormat.Integer(StatisticsConstants.Rhythm.LongBreakDays)} days without a message between the first and " +
        "the last day with messages, and the share of those days they took.";

    public static string Reading(RhythmBand band) => band switch
    {
        RhythmBand.FairlyEven => "flows fairly evenly",
        RhythmBand.Bursts => "comes in bursts",
        RhythmBand.SharpBursts => "comes in sharp bursts",
        _ => throw new ArgumentOutOfRangeException(nameof(band), band, null),
    };

    public static string Word(RhythmBand band) => band switch
    {
        RhythmBand.FairlyEven => "fairly even",
        RhythmBand.Bursts => "bursts",
        RhythmBand.SharpBursts => "sharp bursts",
        _ => throw new ArgumentOutOfRangeException(nameof(band), band, null),
    };

    public static string Labeled(double burstiness) =>
        $"{Word(RhythmStatistics.BandOf(burstiness))} · {NumberFormat.Decimal2(burstiness)}";

    public static string Burstiness(double? value) => value is { } number ? NumberFormat.Decimal2(number) : Placeholder.Missing;

    public static string DaysWithMessages(RhythmStatistics rhythm) => rhythm.DaysWithMessagesShare is { } share
        ? $"{NumberFormat.Percent(share)} of {NumberFormat.Integer(rhythm.SpanDays)}"
        : Placeholder.Missing;

    public static string LongBreaks(RhythmStatistics rhythm) => rhythm.LongBreaksShare switch
    {
        null => Placeholder.Missing,
        _ when rhythm.LongBreaksCount == 0 => "none",
        { } share => $"{NumberFormat.Integer(rhythm.LongBreaksCount)} · {NumberFormat.Percent(share)} of the time",
    };

    public static string AcrossDays(RhythmStatistics rhythm)
    {
        if (rhythm.DaysWithMessagesShare is not { } share)
            return string.Empty;

        string days = $"Across days, messages on {NumberFormat.Percent(share)} of {NumberFormat.Quantity(rhythm.SpanDays, "day")}; ";
        return rhythm.LongBreaksCount == 0
            ? days + "no break lasted a month."
            : days + $"{NumberFormat.Quantity(rhythm.LongBreaksCount, "break")} of a month or more took " +
              $"{NumberFormat.Percent(rhythm.LongBreaksShare ?? 0)} of the time.";
    }
}
