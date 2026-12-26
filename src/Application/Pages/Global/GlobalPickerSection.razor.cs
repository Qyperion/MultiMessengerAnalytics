using AntDesign;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Navigation;

namespace MultiMessengerAnalytics.Application.Pages.Global;

/// <summary>Count, "Select all" and table share the filtered rows, so a filter selects all matches.</summary>
public class GlobalPickerSectionComponent : ComponentBase
{
    [Inject]
    protected ScopedAppState AppState { get; set; } = default!;

    [Parameter, EditorRequired]
    public string Title { get; set; } = string.Empty;

    [Parameter]
    public RenderFragment? TitleExtra { get; set; }

    [Parameter, EditorRequired]
    public IReadOnlyList<GlobalChatPickerRow> Rows { get; set; } = [];

    /// <summary>Kept by the page, so the text survives the run view and a reread of the persisted state.</summary>
    [Parameter]
    public string? Filter { get; set; }

    [Parameter]
    public EventCallback<string?> FilterChanged { get; set; }

    /// <summary>Read only: a checkbox raises <see cref="OnToggle"/>; the page sets and saves the selection.</summary>
    [Parameter, EditorRequired]
    public GlobalChatSelectionState Selection { get; set; } = new();

    [Parameter]
    public EventCallback<(IReadOnlyList<GlobalChatPickerRow> Rows, bool Included)> OnToggle { get; set; }

    [Parameter]
    public bool ShowsMembers { get; set; }

    /// <summary>An AntDesign icon name.</summary>
    [Parameter]
    public string FallbackIcon { get; set; } = ConversationLists.PrivateChats.AvatarIcon;

    [Parameter, EditorRequired]
    public string NoChatsText { get; set; } = string.Empty;

    /// <summary>The noun the pagination counts in, singular.</summary>
    [Parameter, EditorRequired]
    public string PaginationUnit { get; set; } = string.Empty;

    protected IReadOnlyList<GlobalChatPickerRow> VisibleRows => ApplyFilter(Rows, Filter);

    protected bool AnySelected => VisibleRows.Any(Selection.IsSelected);

    /// <summary>The page starts the scouts that fill the counts; once they stop, a count still missing never comes.</summary>
    protected bool IsCounting => AppState.IsCountingMessages;

    private static IReadOnlyList<GlobalChatPickerRow> ApplyFilter(IReadOnlyList<GlobalChatPickerRow> rows, string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
            return rows;

        var needle = filter.Trim();
        return [.. rows.Where(row => row.Name?.Contains(needle, StringComparison.OrdinalIgnoreCase) == true)];
    }

    /// <summary>A current summary asks for nothing, so it stays quiet; the other states keep their labels.</summary>
    protected static bool ShowsAsCheck(GlobalSummaryState state) => state == GlobalSummaryState.Fresh;

    protected static string SummaryStateLabel(GlobalSummaryState state) => state switch
    {
        GlobalSummaryState.Fresh => "Up to date",
        GlobalSummaryState.Stale => "Needs refresh",
        GlobalSummaryState.Empty => "Empty",
        _ => "Not summarized",
    };

    protected string SummaryStateTooltip(GlobalSummaryState state) => state switch
    {
        GlobalSummaryState.Fresh => "The stored summary is current — a run skips this chat.",
        GlobalSummaryState.Stale => "New messages or changed settings since the last summary — a run updates it.",
        GlobalSummaryState.Empty => GlobalRunLabels.EmptyChatHint,
        _ => $"No summary stored yet — a run {GlobalRunWording.Of(AppState.Services).Gets} and summarizes this chat.",
    };

    protected static TagColor SummaryStateColor(GlobalSummaryState state) => state switch
    {
        GlobalSummaryState.Stale => TagColor.Warning,
        _ => TagColor.Default,
    };
}
