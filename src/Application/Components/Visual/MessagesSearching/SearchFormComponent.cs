using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

public abstract class SearchFormComponent<TOptions> : ComponentBase
    where TOptions : BaseSearchOptions
{
    [Parameter, EditorRequired]
    public TOptions SearchOptions { get; set; } = default!;

    [Parameter, EditorRequired]
    public IReadOnlyList<SearchAuthor> Authors { get; set; } = default!;

    [Parameter, EditorRequired]
    public EventCallback OnFinish { get; set; }

    [Parameter, EditorRequired]
    public EventCallback OnReset { get; set; }

    [Parameter]
    public SearchNoun Noun { get; set; } = SearchNoun.Message;

    /// <summary>The types a search can ask for: those the analysis's source has.</summary>
    [Parameter]
    public MediaTypeSet MediaTypes { get; set; } = MediaTypeSet.Attachments;

    /// <summary>What the searched analysis knows about its messages.</summary>
    [Parameter]
    public SourceData KnownData { get; set; } = SourceData.All;
}

/// <summary>A form with the "Contains media types" field, whose picks the text and the media search share.</summary>
public abstract class MediaTypesSearchFormComponent<TOptions> : SearchFormComponent<TOptions>
    where TOptions : BaseSearchOptions
{
    [Parameter, EditorRequired]
    public IEnumerable<string> SelectedMediaTypes { get; set; } = [];

    [Parameter, EditorRequired]
    public EventCallback<IEnumerable<string>> SelectedMediaTypesChanged { get; set; }
}
