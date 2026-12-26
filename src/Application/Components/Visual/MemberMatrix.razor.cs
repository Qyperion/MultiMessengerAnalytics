using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class MemberMatrixComponent : ComponentBase
{
    [Parameter, EditorRequired] public MemberMatrixModel Model { get; set; } = new([], [], []);

    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    [Parameter] public string? TitleHint { get; set; }

    [Parameter] public string? Caption { get; set; }

    [Parameter] public string CornerLabel { get; set; } = "Member";

    /// <summary>Null hides the row-total column.</summary>
    [Parameter] public string? RowTotalTitle { get; set; }

    /// <summary>Re-rendering per hover move is cheap at the top-K column cap.</summary>
    protected int? HoveredColumn { get; set; }

    [CascadingParameter(Name = CascadeNames.HighlightedMemberId)]
    public string? HighlightedMemberId { get; set; }

    private static readonly HexColor HeatColor = HexColor.Parse(UserColorsPalette.Primary);

    /// <summary>Alpha is capped so even the busiest cell keeps its number readable.</summary>
    protected string? CellStyle(MatrixCell cell)
    {
        if (cell.IsDiagonal || cell.Value <= 0 || Model.MaxValue <= 0)
            return null;

        var alpha = 0.08 + 0.5 * (cell.Value / Model.MaxValue);
        return $"background-color: {HeatColor.ToRgba(alpha)}";
    }

    protected string? ColumnClass(int columnIndex)
    {
        var hovered = HoveredColumn == columnIndex ? "col-hover" : null;
        var highlighted = IsHighlightedIndex(columnIndex) ? MemberHighlight.MatrixColumnClass : null;
        return hovered is null ? highlighted : highlighted is null ? hovered : $"{hovered} {highlighted}";
    }

    protected string? RowClass(MemberMatrixRow row) =>
        MemberHighlight.Matches(HighlightedMemberId, row.MemberId) ? MemberHighlight.MatrixRowClass : null;

    private bool IsHighlightedIndex(int columnIndex) =>
        columnIndex < Model.ColumnMemberIds.Count && MemberHighlight.Matches(HighlightedMemberId, Model.ColumnMemberIds[columnIndex]);

    protected void ClearHover() => HoveredColumn = null;
}
