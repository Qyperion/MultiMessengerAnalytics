using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Messages by month, a row per year in that year's color. A month the history does not reach is null, which
/// is no silence; a month that holds no message is zero.</summary>
public sealed record YearMonthActivity(IReadOnlyList<YearMonthRow> Years)
{
    public const int MonthsInYear = 12;

    public static YearMonthActivity Empty { get; } = new([]);

    /// <summary>Over every year of the chart, a partial month counted as it is.</summary>
    public IReadOnlyList<int> MonthTotals { get; } =
        [.. Enumerable.Range(0, MonthsInYear).Select(month => Years.Sum(year => year.Months[month] ?? 0))];

    public int BusiestMonth { get; } = Years.SelectMany(year => year.Months).Select(count => count ?? 0).DefaultIfEmpty().Max();

    public bool HasMonths => Years.Any(year => year.Months.Any(count => count.HasValue));

    /// <summary>The year's color, the paler the fewer messages the month holds against the busiest month of the whole
    /// chart — one scale for every row, so two years compare by shade. Even an empty month keeps a trace of the color,
    /// which tells it from a month outside the history.</summary>
    public string CellColor(YearMonthRow year, int count)
    {
        double share = BusiestMonth == 0 ? 0 : (double)count / BusiestMonth;
        return HexColor.Parse(year.Color).TowardWhite(PalestCellFade * (1 - share), MidpointRounding.AwayFromZero).ToString();
    }

    private const double PalestCellFade = 0.94;
}

/// <param name="PartialNote">Set for a year the chart holds only a part of: "in progress", "from 17 May".</param>
public sealed record YearMonthRow(int Year, string Color, IReadOnlyList<int?> Months, string? PartialNote)
{
    public int Total { get; } = Months.Sum(count => count ?? 0);
}
