using AntDesign;
using AntDesign.TableModels;

using ApexCharts;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;

using System.Globalization;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class GroupBreakdownTableComponent : ComponentBase
{
    [Parameter, EditorRequired] public GroupBreakdown Breakdown { get; set; } = new([], []);

    [Parameter] public string? Title { get; set; }

    [Parameter] public string? Caption { get; set; }

    [Parameter, EditorRequired] public string EmptyText { get; set; } = "";

    [Parameter] public bool ShowBar { get; set; } = true;

    [Parameter] public bool ShowTable { get; set; } = true;

    [Parameter] public string NameColumnTitle { get; set; } = "Member";

    [Parameter] public string BarValueAxisTitle { get; set; } = "Count";

    [Parameter] public string BarSeriesName { get; set; } = "Value";

    /// <summary>The two columns whose sum ranks the rows: each bar is then stacked from them, in the category colors
    /// instead of the member's own.</summary>
    [Parameter] public (int First, int Second)? BarSplit { get; set; }

    [Parameter] public Func<GroupBreakdownRow, string?>? RowLink { get; set; }

    [Parameter] public int BarValueDecimals { get; set; } = 3;

    [Parameter] public bool FixedBarValueDecimals { get; set; }

    [Parameter] public BarValueUnit BarValueUnit { get; set; }

    [CascadingParameter(Name = CascadeNames.HighlightedMemberId)]
    public string? HighlightedMemberId { get; set; }

    [CascadingParameter(Name = CascadeNames.MemberColors)]
    public MemberColors? MemberColors { get; set; }

    protected ApexChartOptions<GroupBreakdownRow> BarOptions { get; private set; } = default!;

    protected IReadOnlyList<int> ShownColumns { get; private set; } = [];

    protected static readonly SortDirection[] DescendingFirst = [SortDirection.Descending, SortDirection.Ascending, SortDirection.None];

    protected IReadOnlyList<GroupBreakdownRow> TableRows { get; private set; } = [];

    protected IReadOnlyList<GroupBreakdownRow> TableTailRows { get; private set; } = [];

    protected string TableLayout { get; private set; } = "";

    // Fewer bars make a plot shorter than the rotated name-axis title, which then lies across the names.
    private const int MinBarsBesideNameAxisTitle = 3;

    private IReadOnlySet<int> _sortableColumns = new HashSet<int>();

    private (int ColumnIndex, bool Descending)? _sort;

    // Captured by RowClassName during render, so OnAfterRender can force-open the fold.
    private RowData<GroupBreakdownRow>? _othersRow;

    // The fold opens once per pick, so a later manual collapse sticks.
    private string? _autoExpandedFor;

    protected bool ShowChart => ShowBar && Breakdown.NamedRows.Count > 0;

    protected int ChartHeight => RankedBarChartHeight(Breakdown.NamedRows.Count) + (BarSplit is null ? 0 : SplitBarLegendHeightPx);

    private (GroupBreakdown Breakdown, IReadOnlyDictionary<string, string> ColorMap, IReadOnlyList<GroupBreakdownRow> Rows, IReadOnlyList<string> Colors)? _barColors;

    protected string BarColor(GroupBreakdownRow row)
    {
        if (MemberColors is not { ColorMap: var colorMap })
            return UserColorsPalette.Primary;

        if (_barColors is not { } shown || !ReferenceEquals(shown.Breakdown, Breakdown) || !ReferenceEquals(shown.ColorMap, colorMap))
        {
            var rows = Breakdown.NamedRows;
            shown = (Breakdown, colorMap, rows, UserColorsPalette.ShownMemberColors(colorMap, [.. rows.Select(named => named.UserId)]));
            _barColors = shown;
        }

        for (int i = 0; i < shown.Rows.Count; i++)
        {
            if (ReferenceEquals(shown.Rows[i], row))
                return shown.Colors[i];
        }

        return UserColorsPalette.MemberColor(colorMap, row.UserId);
    }

    protected bool IsRowExpandable(RowData<GroupBreakdownRow> row) => RowHasExpandableTail(row.Data);

    protected bool HasTail => Breakdown.TailRows.Count > 0;

    /// <summary>"Others" folds many rows into one, so it holds no place in the ranking.</summary>
    protected static string RankText(GroupBreakdownRow row) => row.IsOthers ? string.Empty : NumberFormat.Integer(row.Rank);

    protected ColumnAlign AlignOf(int columnIndex) =>
        Breakdown.TagColumns.Contains(columnIndex) ? ColumnAlign.Left : ColumnAlign.Right;

    protected bool IsTagCell(GroupBreakdownRow row, int columnIndex) =>
        Breakdown.TagColumns.Contains(columnIndex) && row.CellAt(columnIndex) != BreakdownColumn.BlankCell;

    protected bool RowHasExpandableTail(GroupBreakdownRow row) => row.IsOthers && Breakdown.TailRows.Count > 0;

    protected string? RowClassName(RowData<GroupBreakdownRow> row)
    {
        if (row.Data.IsOthers)
            _othersRow = row;

        return MemberHighlight.RowClassFor(HighlightedMemberId, row.Data.UserId);
    }

    protected bool HighlightIsInTail() =>
        Breakdown.TailRows.Any(row => MemberHighlight.Matches(HighlightedMemberId, row.UserId));

    protected bool IsSortable(int columnIndex) => _sortableColumns.Contains(columnIndex);

    protected string? SortValuePath(int columnIndex) =>
        IsSortable(columnIndex)
            ? string.Create(CultureInfo.InvariantCulture, $"{nameof(GroupBreakdownRow.SortValues)}[{columnIndex}]")
            : null;

    protected async Task OnTableChange(QueryModel<GroupBreakdownRow> query)
    {
        _sort = SortOf(query.SortModel.FirstOrDefault(model => model.SortDirection != SortDirection.None));
        ArrangeRows();

        // AntDesign's Table skips the first parameter update after a row is expanded or collapsed, so the reordered rows
        // would stay unshown; yielding renders this component once more and hands them over again.
        await Task.Yield();
    }

    private (int ColumnIndex, bool Descending)? SortOf(ITableSortModel? model)
    {
        if (model is null)
            return null;

        foreach (var columnIndex in ShownColumns)
        {
            if (SortValuePath(columnIndex) == model.FieldName)
                return (columnIndex, model.SortDirection == SortDirection.Descending);
        }
        return null;
    }

    private void ArrangeRows()
    {
        (TableRows, TableTailRows) = _sort is { } sort
            ? (GroupBreakdown.SortedBy(Breakdown.Rows, sort.ColumnIndex, sort.Descending),
               GroupBreakdown.SortedBy(Breakdown.TailRows, sort.ColumnIndex, sort.Descending))
            : (Breakdown.Rows, Breakdown.TailRows);
    }

    protected override void OnParametersSet()
    {
        BarOptions = BuildBarOptions(NameColumnTitle, BarValueAxisTitle, BarValueDecimals, FixedBarValueDecimals, BarValueUnit);
        if (BarSplit is not null)
            SplitRankedBars(BarOptions);
        ShownColumns = Breakdown.ShownColumns;
        _sortableColumns = ShownColumns.Where(Breakdown.IsSortable).ToHashSet();
        var layout = string.Join(',', ShownColumns.Select(index =>
            string.Create(CultureInfo.InvariantCulture, $"{index}{(IsSortable(index) ? "+" : "")}")));
        if (layout != TableLayout)
        {
            TableLayout = layout;
            _sort = null;
        }
        ArrangeRows();
        FitNameAxis(BarOptions, Breakdown.NamedRows.Select(row => row.Name));
        if (Breakdown.NamedRows.Count < MinBarsBesideNameAxisTitle)
            BarOptions.Yaxis[0].Title = null;
        var barValues = Breakdown.NamedRows.Select(row => row.BarValue).ToList();
        if (DurationFormatters(BarValueUnit) is { } duration)
        {
            UseRoundDurationAxis(BarOptions, barValues, BarValueUnit == BarValueUnit.Minutes ? 60 : 1, duration.Tick);
            return;
        }
        UseWholeNumberTicks(BarOptions, barValues);
        if (barValues.Any(value => value % 1 != 0))
            UseRoundFractionalAxis(BarOptions, barValues);
    }

    protected override void OnAfterRender(bool firstRender)
    {
        if (string.IsNullOrEmpty(HighlightedMemberId))
        {
            _autoExpandedFor = null;
            return;
        }

        if (_autoExpandedFor == HighlightedMemberId)
            return;

        _autoExpandedFor = HighlightedMemberId;

        // Setting Expanded raises the table's own ExpandedChanged, so the tail renders without re-templating anything.
        if (_othersRow is not null && HighlightIsInTail() && !_othersRow.Expanded)
        {
            _othersRow.Expanded = true;
            StateHasChanged();
        }
    }

    private static ApexChartOptions<GroupBreakdownRow> BuildBarOptions(
        string nameAxisTitle, string valueAxisTitle, int decimals, bool fixedLabelDecimals, BarValueUnit unit)
    {
        // Without a formatter ApexCharts prints raw doubles, so a fractional metric (e.g. betweenness) shows 13+ digits.
        var duration = DurationFormatters(unit);
        var tickFormatter = duration?.Tick ?? ApexFormatterJs.UpToDecimals(decimals);
        var labelFormatter = duration?.Value ?? (fixedLabelDecimals ? ApexFormatterJs.FixedDecimals(decimals) : tickFormatter);
        var options = CreateRankedBarOptions<GroupBreakdownRow>(
            [UserColorsPalette.Primary], nameAxisTitle, valueAxisTitle, dataLabelFormatterJs: labelFormatter,
            tooltipFormatterJs: duration?.Value);
        options.Xaxis.Labels = new XAxisLabels { Formatter = tickFormatter };
        return options;
    }

    private static (string Value, string Tick)? DurationFormatters(BarValueUnit unit) => unit switch
    {
        BarValueUnit.Seconds => (ApexFormatterJs.SecondsAsDuration, ApexFormatterJs.SecondsAsDuration),
        BarValueUnit.Minutes => (ApexFormatterJs.MinutesAsDuration, ApexFormatterJs.MinutesAsDurationTick),
        _ => null,
    };
}
