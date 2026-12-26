using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.MessagesSearching;

namespace MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

public class SearchOutcomeComponent : ComponentBase
{
    // EditorRequired: every search tab passes its own results.
    [Parameter, EditorRequired] public SearchResults Results { get; set; } = default!;

    [Parameter] public SearchNoun Noun { get; set; } = SearchNoun.Message;

    [Parameter] public RenderFragment? ChildContent { get; set; }
}
