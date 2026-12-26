using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Utilities;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class TablePaginationComponent : ComponentBase
{
    // AntDesign's own size-changer boundary: below it every size leaves a handful of pages at most.
    internal const int SizeChoiceAbove = 50;

    protected const string PaginationClass = "ant-table-pagination ant-table-pagination-right";

    [Parameter, EditorRequired] public int Total { get; set; }

    [Parameter, EditorRequired] public int PageSize { get; set; }

    [Parameter] public int Current { get; set; } = 1;

    [Parameter, EditorRequired] public EventCallback<PaginationEventArgs> OnChange { get; set; }

    /// <summary>Singular ("host", "chat").</summary>
    [Parameter] public string Unit { get; set; } = "row";

    /// <summary>Only for an irregular plural of <see cref="Unit"/>.</summary>
    [Parameter] public string? UnitPlural { get; set; }

    [Parameter] public bool OffersPageSizes { get; set; } = true;

    protected bool ShowSizeChanger => OffersPageSizes && Total > SizeChoiceAbove;

    protected bool IsShown => Total > PageSize || ShowSizeChanger;

    // AntDesign's Table keeps its page when its rows change in place: fewer rows may leave it past the last page, where it
    // shows none.
    protected override Task OnParametersSetAsync() => Total > 0 && Total <= (Current - 1) * PageSize
        ? OnChange.InvokeAsync(new PaginationEventArgs(1, PageSize))
        : Task.CompletedTask;

    protected Func<PaginationTotalContext, string> TotalLabel => context =>
        $"{NumberFormat.Integer(context.Range.from)}–{NumberFormat.Integer(context.Range.to)} of {NumberFormat.Quantity(context.Total, Unit, UnitPlural)}";
}
