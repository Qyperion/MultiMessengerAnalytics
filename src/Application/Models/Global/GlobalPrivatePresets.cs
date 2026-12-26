namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>The two choices of private chats the picker offers in one click. Neither takes the chat with oneself or the
/// messenger's own: they are no conversation, and only a hand-ticked box adds them.</summary>
public static class GlobalPrivatePresets
{
    public const string OnlyHumanChats = "humans";
    public const string IncludeBots = "bots";

    private static readonly string[] All = [OnlyHumanChats, IncludeBots];

    /// <summary>Null when the selection is hand-tuned to neither. Without bots both choose the same rows, which read as
    /// the first.</summary>
    public static string? Of(GlobalChatSelectionState selection, IReadOnlyList<GlobalChatPickerRow> rows) =>
        Array.Find(All, preset => Chooses(selection, rows, RowsOf(preset)));

    public static void Apply(GlobalChatSelectionState selection, IReadOnlyList<GlobalChatPickerRow> rows, string preset)
    {
        var chosen = RowsOf(preset);
        foreach (var row in rows)
            selection.Set(row, chosen(row));
    }

    private static Func<GlobalChatPickerRow, bool> RowsOf(string preset) => preset switch
    {
        OnlyHumanChats => row => row.IsConversationWithPerson,
        IncludeBots => row => row.IsConversationWithPersonOrBot,
        _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, null),
    };

    private static bool Chooses(GlobalChatSelectionState selection, IReadOnlyList<GlobalChatPickerRow> rows, Func<GlobalChatPickerRow, bool> chosen) =>
        rows.Any(chosen) && rows.All(row => selection.IsSelected(row) == chosen(row));
}
