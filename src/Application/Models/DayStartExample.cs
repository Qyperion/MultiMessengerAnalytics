using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Application.Models;

public readonly record struct DayStartExample(DateTime Moment, DateTime Day)
{
    public bool CountsTowardThePreviousDay => Moment.Date != Day;

    /// <param name="now">Wall-clock time in the user's zone.</param>
    public static DayStartExample For(DayBoundary boundary, DateTime now)
    {
        var nextDate = boundary.DayOf(now).AddDays(1);
        var moment = boundary.StartHour == 0
            ? nextDate.AddMinutes(-30)
            : nextDate.AddHours((boundary.StartHour - 1) / 2).AddMinutes(30);
        return new DayStartExample(moment, boundary.DayOf(moment));
    }
}
