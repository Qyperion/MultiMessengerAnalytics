namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary><see cref="RowClass"/> is styled in the shared stylesheet, which reaches the rows AntDesign's Table
/// renders.</summary>
public static class MemberHighlight
{
    public const string RowClass = "member-highlight";

    public const string MatrixRowClass = "member-highlight-row";

    public const string MatrixColumnClass = "member-highlight-col";

    public static bool Matches(string? highlightedId, string? rowId) =>
        !string.IsNullOrEmpty(highlightedId) && rowId == highlightedId;

    public static string? RowClassFor(string? highlightedId, string? rowId) =>
        Matches(highlightedId, rowId) ? RowClass : null;
}
