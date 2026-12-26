using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.MessagesSearching;

namespace MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

public class SearchAuthorsFieldComponent : ComponentBase
{
    [Parameter, EditorRequired]
    public BaseSearchOptions SearchOptions { get; set; } = default!;

    [Parameter, EditorRequired]
    public IReadOnlyList<SearchAuthor> Authors { get; set; } = default!;

    [Parameter]
    public SearchNoun Noun { get; set; } = SearchNoun.Message;
}
