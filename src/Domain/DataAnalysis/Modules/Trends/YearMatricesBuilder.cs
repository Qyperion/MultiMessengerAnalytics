using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;

internal static class YearMatricesBuilder
{
    public static (IReadOnlyList<HourlyYearActivity> Hourly, IReadOnlyList<WeekdayYearActivity> Weekday) Build(
        IReadOnlyList<Message> messages)
    {
        var hourly = new List<HourlyYearActivity>();
        var weekday = new List<WeekdayYearActivity>();
        foreach (var year in messages.GroupBy(message => message.Date.Year).OrderBy(group => group.Key))
        {
            var countsByHour = new int[HourWeekdayGrid.HourBins];
            var countsByWeekday = new int[HourWeekdayGrid.WeekdayBins];
            int total = 0;
            foreach (var message in year)
            {
                countsByHour[message.Date.Hour]++;
                countsByWeekday[(int)message.Date.DayOfWeek]++;
                total++;
            }

            hourly.Add(new HourlyYearActivity { Year = year.Key, CountsByHour = countsByHour, TotalForYear = total });
            weekday.Add(new WeekdayYearActivity { Year = year.Key, CountsByWeekday = countsByWeekday, TotalForYear = total });
        }

        return (hourly, weekday);
    }
}
