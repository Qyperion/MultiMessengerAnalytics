using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Models;

/// <summary>Format gets a single member for a named row and the whole folded tail for the "Others" row.</summary>
/// <param name="IsBlank">Needed when "nothing" formats as a number ("0", "0 B"); null compares to BlankCell.</param>
public sealed record BreakdownColumn(
    string Title,
    Func<IReadOnlyList<UserMessagesStatistics>, string> Format,
    Func<UserMessagesStatistics, bool>? IsBlank = null,
    string? Hint = null,
    Func<UserMessagesStatistics, double?>? SortValue = null)
{
    public const string BlankCell = Placeholder.Missing;

    public bool IsBlankFor(UserMessagesStatistics member) => IsBlank?.Invoke(member) ?? Format([member]) == BlankCell;

    /// <param name="blankWhenZero">A column nobody has a count in is then left out.</param>
    public static BreakdownColumn Sum(
        string title, Func<UserMessagesStatistics, long> count, bool blankWhenZero = false) =>
        new(title,
            members => NumberFormat.Integer(members.Sum(count)),
            blankWhenZero ? member => count(member) == 0 : null,
            SortValue: member => count(member));

    /// <summary>A count of days, sessions, people or words that members can share: a sum over the folded tail would count
    /// one of them for each member, so the "Others" row shows <see cref="BlankCell"/>.</summary>
    public static BreakdownColumn PerMemberCount(string title, Func<UserMessagesStatistics, long> count, string? hint = null) =>
        new(title,
            members => members.Count == 1 ? NumberFormat.Integer(count(members[0])) : BlankCell,
            Hint: hint,
            SortValue: member => count(member));

    /// <summary>A share, an average or a rate: the "Others" row shows <see cref="BlankCell"/>.</summary>
    public static BreakdownColumn PerMember(
        string title, Func<UserMessagesStatistics, double?> value, Func<double, string> format, string? hint = null) =>
        new(title,
            members => members.Count == 1 && value(members[0]) is { } single ? format(single) : BlankCell,
            Hint: hint,
            SortValue: value);
}

/// <summary>UserId is null only on the aggregate "Others" row; the folded tail rows carry theirs.</summary>
public sealed record GroupBreakdownRow(
    int Rank, string Name, double BarValue, IReadOnlyList<string> Cells, bool IsOthers, string? UserId = null)
{
    public IReadOnlyList<double?> SortValues { get; init; } = [];

    public double? SortValueAt(int columnIndex) => columnIndex < SortValues.Count ? SortValues[columnIndex] : null;

    public string CellAt(int columnIndex) => columnIndex < Cells.Count ? Cells[columnIndex] : BreakdownColumn.BlankCell;
}

public sealed record GroupBreakdown(IReadOnlyList<string> ColumnTitles, IReadOnlyList<GroupBreakdownRow> Rows)
{
    /// <summary>Hidden members, ranked on from K+1; kept out of <see cref="Rows"/> and the magnitude bar.</summary>
    public IReadOnlyList<GroupBreakdownRow> TailRows { get; init; } = [];

    public IReadOnlyList<string?> ColumnHints { get; init; } = [];

    /// <summary>Left out by the table but kept in the lists, so <see cref="ColumnHints"/> stay aligned.</summary>
    public IReadOnlySet<int> BlankColumns { get; init; } = new HashSet<int>();

    /// <summary>Columns of a kind, such as a post type: a tag on the left, as the kind is shown elsewhere.</summary>
    public IReadOnlySet<int> TagColumns { get; init; } = new HashSet<int>();

    public string? ColumnHintAt(int index) => index < ColumnHints.Count ? ColumnHints[index] : null;

    public IReadOnlyList<int> ShownColumns =>
        Enumerable.Range(0, ColumnTitles.Count).Where(index => !BlankColumns.Contains(index)).ToList();

    public bool HasRows => Rows.Count > 0;

    public bool HasOthers => Rows.Any(row => row.IsOthers);

    public IReadOnlyList<GroupBreakdownRow> NamedRows => Rows.Where(row => !row.IsOthers).ToList();

    public bool IsSortable(int columnIndex) =>
        Rows.All(row => columnIndex < row.SortValues.Count) && Rows.Any(row => row.SortValues[columnIndex] is not null);

    public static IReadOnlyList<GroupBreakdownRow> SortedBy(
        IReadOnlyList<GroupBreakdownRow> rows, int columnIndex, bool descending)
    {
        var valued = rows.Where(row => !row.IsOthers && row.SortValueAt(columnIndex) is not null);
        return
        [
            .. descending
                ? valued.OrderByDescending(row => row.SortValueAt(columnIndex))
                : valued.OrderBy(row => row.SortValueAt(columnIndex)),
            .. rows.Where(row => !row.IsOthers && row.SortValueAt(columnIndex) is null),
            .. rows.Where(row => row.IsOthers),
        ];
    }
}
