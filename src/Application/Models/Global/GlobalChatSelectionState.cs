using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <summary>Stores only deviations from <see cref="GlobalChatPickerRow.DefaultIncluded"/>, so a chat that appears later
/// follows the default instead of vanishing.</summary>
public sealed class GlobalChatSelectionState
{
    private readonly Dictionary<(ConversationKind Kind, string Id), bool> _overrides;

    public GlobalChatSelectionState() => _overrides = [];

    private GlobalChatSelectionState(Dictionary<(ConversationKind, string), bool> overrides) => _overrides = overrides;

    public bool IsSelected(GlobalChatPickerRow row) =>
        _overrides.TryGetValue((row.Kind, row.DialogId), out var included) ? included : row.DefaultIncluded;

    public void Set(GlobalChatPickerRow row, bool included)
    {
        if (included == row.DefaultIncluded)
            _overrides.Remove((row.Kind, row.DialogId));
        else
            _overrides[(row.Kind, row.DialogId)] = included;
    }

    public void SetMany(IEnumerable<GlobalChatPickerRow> rows, bool included)
    {
        foreach (var row in rows)
            Set(row, included);
    }

    public int SelectedCount(IEnumerable<GlobalChatPickerRow> rows) => rows.Count(IsSelected);

    public bool AllSelected(IReadOnlyCollection<GlobalChatPickerRow> rows) => rows.Count > 0 && rows.All(IsSelected);

    public IReadOnlyList<GlobalChatSelection> ToSelections(IEnumerable<GlobalChatPickerRow> rows) =>
        [.. rows.Where(IsSelected).Select(row => new GlobalChatSelection { Kind = row.Kind, Id = row.Id })];

    public IReadOnlyList<GlobalSelectionOverride> ToOverrides() =>
        [.. _overrides.Select(entry => new GlobalSelectionOverride
        {
            Kind = entry.Key.Kind.ToDialogKind(),
            DialogId = entry.Key.Id,
            Included = entry.Value,
        })];

    public static GlobalChatSelectionState FromOverrides(IReadOnlyList<GlobalSelectionOverride> overrides)
    {
        var map = new Dictionary<(ConversationKind, string), bool>();
        foreach (var entry in overrides)
            map[(entry.Kind.ToConversationKind(), entry.DialogId)] = entry.Included;

        return new GlobalChatSelectionState(map);
    }
}
