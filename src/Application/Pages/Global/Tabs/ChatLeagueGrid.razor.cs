using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;

namespace MultiMessengerAnalytics.Application.Pages.Global.Tabs;

public class ChatLeagueGridComponent : ComponentBase
{
    [Parameter, EditorRequired] public IReadOnlyList<ChatLeague> Leagues { get; set; } = [];

    [Parameter, EditorRequired] public Func<ChatLeague, GroupBreakdown> Breakdown { get; set; } = default!;

    [CascadingParameter(Name = CascadeNames.HighlightedChatId)]
    protected string? HighlightedChatId { get; set; }
}
