using ApexCharts;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

using System.Globalization;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class GlobalRelationshipsLifecycleTabComponent : GlobalRelationshipsTabBase
{
    // Public so ApexChart's TItem resolves in the generated Razor class.
    public sealed record LifecyclePoint(string Year, int NewChats, int QuietChats);

    public sealed record RecencyDonutSlice(string Label, int Count);

    public sealed record CircleYearPoint(string Year, int People);

    public sealed record CircleYearSeries(string Name, IReadOnlyList<CircleYearPoint> Points);

    protected OwnerCircles? Circles => IsGroup || !View.HasCircles ? null : View.Circles;

    protected IReadOnlyList<CircleLayerRow> CircleLayers => View.CircleLayers;

    protected IReadOnlyList<CircleMoveRow> CircleMoves => View.CircleMoves;

    // The first two layers are few enough to name; the outer ones are only counted.
    private const int NamedCircleLayers = 2;

    protected IEnumerable<CircleLayerRow> NamedLayers => CircleLayers.Take(NamedCircleLayers);

    protected IEnumerable<CircleLayerRow> CountedLayers => CircleLayers.Skip(NamedCircleLayers);

    protected static string LayerHeading(CircleLayerRow layer) =>
        $"{layer.Title} · {NumberFormat.Quantity(layer.People.Count, "person", "people")}";

    protected const string CirclesHint =
        "The sizes follow Dunbar's circles: about 5 people we lean on, 15 close friends, 50 friends and 150 people we keep up with.";

    protected static string AtLeastTitle(int threshold) => $"At least {NumberFormat.Integer(threshold)}";

    protected static string AtLeastHint(int threshold, OwnerCircles circles) =>
        $"How many people I exchanged at least {NumberFormat.Quantity(threshold, "message")} with, both sides counted, " +
        $"from {CirclesWindowLabel(circles)}.";

    protected static string LayerLabel(int layer) => GlobalRelationshipsView.CircleLayerLabel(layer);

    protected static string MoveLabel(CircleMoveKind kind) => kind switch
    {
        CircleMoveKind.JoinedTopFifteen => "Joined the top 15",
        CircleMoveKind.LeftTopFifteen => "Left the top 15",
        CircleMoveKind.MovedUp => "Moved closer",
        _ => "Moved further",
    };

    protected static string CirclesWindowLabel(OwnerCircles circles) =>
        $"{DateFormat.Day(circles.WindowStart)} to {DateFormat.Day(circles.WindowEnd)}";

    protected static string CirclesWindowDays => NumberFormat.Quantity(StatisticsConstants.Circles.WindowDays, "day");

    protected IReadOnlyList<CircleYearSeries> CircleYears => GetOrCompute(nameof(CircleYears), () =>
        (IReadOnlyList<CircleYearSeries>)(Circles is { } circles
            ? StatisticsConstants.Circles.TrustThresholds.Select((threshold, band) => new CircleYearSeries(
                    BandName(band),
                    [.. circles.ByYear.Select(year => new CircleYearPoint(year.Year.ToString(CultureInfo.InvariantCulture), year.PeopleInBand[band]))]))
                .ToList()
            : []));

    private static string BandName(int band) => band + 1 < StatisticsConstants.Circles.TrustThresholds.Count
        ? $"{NumberFormat.Integer(StatisticsConstants.Circles.TrustThresholds[band])}–{NumberFormat.Integer(StatisticsConstants.Circles.TrustThresholds[band + 1] - 1)} messages"
        : $"{NumberFormat.Integer(StatisticsConstants.Circles.TrustThresholds[band])}+ messages";

    protected ApexChartOptions<CircleYearPoint> CircleYearsOptions => GetOrCompute(nameof(CircleYearsOptions), () =>
        CreateChartOptions<CircleYearPoint>(
            colors: [.. StatisticsConstants.Circles.TrustThresholds.Select((_, index) => UserColorsPalette.ColorAt(index))],
            yAxisTitle: "People",
            xAxisTitle: "Year",
            stacked: true));

    protected bool HasLifecycle => View.HasLifecycle;

    protected IReadOnlyList<LifecyclePoint> LifecyclePoints => GetOrCompute(nameof(LifecyclePoints), () =>
        (IReadOnlyList<LifecyclePoint>)View.Lifecycle
            .Select(year => new LifecyclePoint(year.Year.ToString(CultureInfo.InvariantCulture), year.NewChats, year.QuietChats))
            .ToList());

    protected ApexChartOptions<LifecyclePoint> LifecycleOptions => GetOrCompute(nameof(LifecycleOptions), () =>
        CreateChartOptions<LifecyclePoint>(
            colors: [UserColorsPalette.Primary, UserColorsPalette.Others],
            yAxisTitle: "Chats",
            xAxisTitle: "Year"));

    protected bool HasRecency => View.HasRecency;

    protected IReadOnlyList<RecencyDonutSlice> RecencySlices => GetOrCompute(nameof(RecencySlices), () =>
        (IReadOnlyList<RecencyDonutSlice>)View.RecencySlices
            .Select(slice => new RecencyDonutSlice(RecencyStyle.Label(slice.Recency), slice.Count))
            .ToList());

    protected ApexChartOptions<RecencyDonutSlice> RecencyOptions => GetOrCompute(nameof(RecencyOptions), () =>
        CreateCircularChartOptions<RecencyDonutSlice>(
            colors: View.RecencySlices.Select(slice => RecencyStyle.ChartColor(slice.Recency)).ToList(),
            donutTotalLabel: "Chats"));

    protected bool HasQuietChats => View.HasQuietChats;
    protected IReadOnlyList<QuietChatRow> QuietChats => View.QuietChats;

    protected bool HasChatsOfTheYear => View.HasChatsOfTheYear;
    protected IReadOnlyList<ChatOfYearRow> ChatsOfTheYear => View.ChatsOfTheYear;
}
