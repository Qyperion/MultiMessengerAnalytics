using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class CappedRowsComponent<TItem> : ComponentBase
{
    [Parameter, EditorRequired] public IReadOnlyList<TItem> Items { get; set; } = [];

    [Parameter] public int Limit { get; set; } = StatisticsDisplayConstants.Tables.LongTableShownRows;

    [Parameter] public string Noun { get; set; } = "members";

    [Parameter, EditorRequired] public Func<TItem, string, bool> InvolvesMember { get; set; } = default!;

    [Parameter, EditorRequired] public RenderFragment<CappedRowsView<TItem>> ChildContent { get; set; } = default!;

    /// <summary>A pick found only past the fold expands the table once per pick, so a later collapse sticks.</summary>
    [CascadingParameter(Name = CascadeNames.HighlightedMemberId)]
    public string? HighlightedMemberId { get; set; }

    protected bool ShowAll { get; set; }

    protected bool HasHiddenRows => Items.Count > Limit;

    protected CappedRowsView<TItem> View => new(ShownRows, IsHighlighted);

    private string? _autoRevealedFor;

    // The table re-reads its data source on a new reference, so the folded list is rebuilt only when its input changes.
    private (IReadOnlyList<TItem> Items, bool ShowAll, IReadOnlyList<TItem> Rows)? _shown;

    private IReadOnlyList<TItem> ShownRows
    {
        get
        {
            if (_shown is not { } shown || !ReferenceEquals(shown.Items, Items) || shown.ShowAll != ShowAll)
            {
                shown = (Items, ShowAll, ShowAll || !HasHiddenRows ? Items : [.. Items.Take(Limit)]);
                _shown = shown;
            }

            return shown.Rows;
        }
    }

    protected override void OnParametersSet()
    {
        if (string.IsNullOrEmpty(HighlightedMemberId))
        {
            _autoRevealedFor = null;
            return;
        }

        if (_autoRevealedFor == HighlightedMemberId)
            return;

        _autoRevealedFor = HighlightedMemberId;

        if (!ShowAll && !Items.Take(Limit).Any(IsHighlighted) && Items.Skip(Limit).Any(IsHighlighted))
            ShowAll = true;
    }

    private bool IsHighlighted(TItem item) =>
        HighlightedMemberId is { Length: > 0 } memberId && InvolvesMember(item, memberId);
}
