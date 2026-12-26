using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

namespace MultiMessengerAnalytics.Application.Pages.Dashboards;

/// <summary>The columns every conversation list shares; a list puts its own between the name and the counts.</summary>
public class ConversationListTableComponent<TRow> : ComponentBase where TRow : class, IConversationListRow
{
    protected const string RowClass = "conversation-row";

    [Parameter, EditorRequired] public ConversationListTableState<TRow> State { get; set; } = default!;

    [Parameter] public RenderFragment<TRow>? OwnColumns { get; set; }
}
