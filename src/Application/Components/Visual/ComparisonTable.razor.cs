using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class ComparisonTableComponent : ComponentBase
{
    [Parameter, EditorRequired] public ComparisonTableModel Model { get; set; } = ComparisonTableModel.Empty;

    [Parameter] public string NameColumnTitle { get; set; } = "";

    // A scope switch changes the set of columns: a new table registers them afresh instead of reshuffling a live one's.
    protected string ColumnsKey => string.Join('|', Model.Columns.Select(column => $"{column.Kind}:{column.Title}"));
}
