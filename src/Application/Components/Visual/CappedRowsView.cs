using AntDesign.TableModels;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public sealed class CappedRowsView<TItem>(IReadOnlyList<TItem> rows, Func<TItem, bool> isHighlighted)
{
    public IReadOnlyList<TItem> Rows { get; } = rows;

    public string? RowClass(RowData<TItem> row) => ClassFor(row.Data);

    public string? ClassFor(TItem item) => isHighlighted(item) ? MemberHighlight.RowClass : null;
}
