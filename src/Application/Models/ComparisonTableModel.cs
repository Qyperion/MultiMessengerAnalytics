using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

namespace MultiMessengerAnalytics.Application.Models;

public enum ComparisonColumnKind
{
    Value,
    Ratio,
}

/// <param name="Hint">What a ratio column divides; a value column has none.</param>
public sealed record ComparisonColumn(string Title, ComparisonColumnKind Kind = ComparisonColumnKind.Value, string? Hint = null)
{
    public static ComparisonColumn Ratio(string hint) => new(ParticipantRatio.ColumnTitle, ComparisonColumnKind.Ratio, hint);
}

/// <param name="Cells">One per column of the table, in its order.</param>
public sealed record ComparisonRow(string Name, IReadOnlyList<string> Cells, string? Tooltip = null);

public sealed record ComparisonTableModel(IReadOnlyList<ComparisonColumn> Columns, IReadOnlyList<ComparisonRow> Rows)
{
    public static ComparisonTableModel Empty { get; } = new([], []);

    public static ComparisonTableModel ForUsers(IReadOnlyList<TableStatItem> rows, IEnumerable<UserMessagesStatistics> users)
    {
        var participants = ComparisonColumns.Participants(users);
        var aggregate = ComparisonColumns.Aggregate(users);
        var pair = ParticipantRatio.PairFor(rows, participants);

        return new(
            [
                .. participants.Select(participant => new ComparisonColumn(MemberDisplayName.OfScope(participant))),
                .. pair is { } hintPair ? [ComparisonColumn.Ratio(ParticipantRatio.Hint(hintPair.First, hintPair.Second))] : Array.Empty<ComparisonColumn>(),
                .. aggregate is { } all ? [new ComparisonColumn(MemberDisplayName.OfScope(all))] : Array.Empty<ComparisonColumn>(),
            ],
            [.. rows.Select(row => new ComparisonRow(
                row.StatName,
                [
                    .. participants.Select(row.ValueFunc),
                    .. pair is { } ratioPair ? [ParticipantRatio.Format(row, ratioPair.First, ratioPair.Second)] : Array.Empty<string>(),
                    .. aggregate is { } all ? [row.ValueFunc(all)] : Array.Empty<string>(),
                ],
                row.Tooltip))]);
    }
}
