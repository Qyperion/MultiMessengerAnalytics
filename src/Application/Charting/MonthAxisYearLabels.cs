using System.Globalization;

namespace MultiMessengerAnalytics.Application.Charting;

/// <summary>A history that begins in a year's last months leaves that year unnamed, so its label does not run into the
/// next January's.</summary>
public static class MonthAxisYearLabels
{
    private const int MonthsInYear = 12;
    private const int MinMonthsBeforeNextYear = 3;

    /// <param name="months">Consecutive, oldest first.</param>
    public static IReadOnlyList<string> Of(IReadOnlyList<DateOnly> months)
    {
        ArgumentNullException.ThrowIfNull(months);

        var labels = new string[months.Count];
        for (var index = 0; index < months.Count; index++)
            labels[index] = months[index].Month == 1 || (index == 0 && NamesFirstYear(months))
                ? months[index].Year.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
        return labels;
    }

    private static bool NamesFirstYear(IReadOnlyList<DateOnly> months)
    {
        var monthsOfFirstYear = MonthsInYear - months[0].Month + 1;
        return monthsOfFirstYear >= MinMonthsBeforeNextYear || monthsOfFirstYear >= months.Count;
    }
}
