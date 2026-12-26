using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Models;

/// <param name="DrawnTo">Where the bar ends on the axis.</param>
/// <param name="TooltipLines">The first one is the tooltip's title. Plain text.</param>
public sealed record TimelineRow(string Name, DateTime From, DateTime DrawnTo, string Color, IReadOnlyList<string> TooltipLines);

public sealed record TimelineLegendEntry(string Label, string Color);

/// <summary>The rows of a timeline chart, a bar each, and the colors it names under it (none for no legend).</summary>
public sealed record TimelineRows(IReadOnlyList<TimelineRow> Rows, IReadOnlyList<TimelineLegendEntry> Legend)
{
    /// <summary>Each bar in the color of its chat's recency; the legend names the classes drawn, the most recent first.</summary>
    public static TimelineRows Of(ChatLifelines lifelines) => new(
        [
            .. lifelines.Lines.Select(line => new TimelineRow(
                line.Name, line.FirstDay, line.DrawnTo, RecencyStyle.ChartColor(line.Recency), TooltipLines(line))),
        ],
        [
            .. lifelines.Lines.Select(line => line.Recency).Distinct().Order()
                .Select(recency => new TimelineLegendEntry(RecencyStyle.Label(recency), RecencyStyle.ChartColor(recency))),
        ]);

    public static TimelineRows Of(MemberLifelines lifelines) => new(
        [
            .. lifelines.Lines.Select(line => new TimelineRow(line.Name, line.FirstDay, line.DrawnTo, line.Fill, TooltipLines(line))),
        ],
        []);

    private static IReadOnlyList<string> TooltipLines(ChatLifeline line) =>
    [
        line.Name,
        $"{RecencyStyle.Label(line.Recency)}: "
            + (line.FirstDay == line.LastDay ? DateFormat.Day(line.FirstDay) : $"{DateFormat.Day(line.FirstDay)} – {DateFormat.Day(line.LastDay)}"),
        NumberFormat.Quantity(line.Messages, "message"),
    ];

    private static IReadOnlyList<string> TooltipLines(MemberLifeline line) =>
    [
        line.Name,
        line.FirstDay.Date == line.LastDay.Date
            ? DateFormat.Day(line.FirstDay)
            : $"{DateFormat.Day(line.FirstDay)} – {DateFormat.Day(line.LastDay)}",
        $"{NumberFormat.Quantity(line.Messages, "message")} · {NumberFormat.Quantity(line.ActiveDays, "active day")}",
    ];
}
