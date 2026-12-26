using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Application.Models;

public sealed record MatrixCell(double Value, string Display, bool IsDiagonal = false)
{
    public static MatrixCell Diagonal { get; } = new(0, Placeholder.Missing, IsDiagonal: true);

    public static MatrixCell Of(int count) => new(count, count > 0 ? NumberFormat.Integer(count) : string.Empty);
}

public sealed record MemberMatrixRow(
    string MemberId,
    string MemberName,
    IReadOnlyList<MatrixCell> Cells,
    string? RowTotal = null);

public sealed record MemberMatrixModel(
    IReadOnlyList<string> ColumnMemberIds,
    IReadOnlyList<string> ColumnNames,
    IReadOnlyList<MemberMatrixRow> Rows)
{
    public bool HasRows => Rows.Count > 0;

    public double MaxValue { get; } = Rows
        .SelectMany(row => row.Cells)
        .Where(cell => !cell.IsDiagonal)
        .Select(cell => cell.Value)
        .DefaultIfEmpty(0)
        .Max();

    /// <summary>The same members down and across.</summary>
    /// <param name="countOf">What the member of the row and the member of the column have between them.</param>
    /// <param name="rowTotalOf">Null for a matrix without row totals.</param>
    public static MemberMatrixModel Of(
        IReadOnlyList<string> memberIds, Func<string, string> nameOf, Func<string, string, int> countOf, Func<string, int>? rowTotalOf = null)
    {
        var names = memberIds.Select(nameOf).ToList();
        return new(memberIds, names,
        [
            .. memberIds.Select((rowId, index) => new MemberMatrixRow(
                rowId,
                names[index],
                [.. memberIds.Select(columnId => columnId == rowId ? MatrixCell.Diagonal : MatrixCell.Of(countOf(rowId, columnId)))],
                rowTotalOf is null ? null : NumberFormat.Integer(rowTotalOf(rowId)))),
        ]);
    }
}
