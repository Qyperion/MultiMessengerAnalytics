using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.MessagesSearching.Models;
using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;

/// <summary>The text and media searches of one analysis with the conversation panel they open; the tab that shows
/// it owns <see cref="Search"/>, so it decides when the search starts over.</summary>
public class MessageSearchTabsComponent : BasicComponent
{
    // Set by the caller on every render.
    [Parameter, EditorRequired] public MessageSearchState Search { get; set; } = default!;

    [Parameter, EditorRequired] public IReadOnlyCollection<Message> Messages { get; set; } = default!;

    [Parameter, EditorRequired] public StatisticsConfiguration Configuration { get; set; } = default!;

    [Parameter, EditorRequired] public Func<MessageWithHighlightings, MessageViewModel> ToView { get; set; } = default!;

    [Parameter, EditorRequired] public ConversationSource ContextSource { get; set; } = default!;

    /// <summary>An empty list leaves the authors field out of both forms, and the sender column out of a chat's hits.</summary>
    [Parameter] public IReadOnlyList<SearchAuthor> Authors { get; set; } = [];

    [Parameter] public SearchNoun Noun { get; set; } = SearchNoun.Message;

    [Parameter] public string ContextLinkText { get; set; } = MessageContextLinkComponent.ShowInChatText;

    /// <summary>A channel's post names its author only when signed: the sender column then shows only beside a signed hit.</summary>
    [Parameter] public bool SendersAreSignatures { get; set; }

    /// <summary>Shown between the text form and its hits.</summary>
    [Parameter] public RenderFragment? TextResultsHeader { get; set; }

    /// <summary>Tab panes after the text and media ones.</summary>
    [Parameter] public RenderFragment? MorePanes { get; set; }

    protected string Plural => $"{char.ToUpperInvariant(Noun.Singular[0])}{Noun.Singular[1..]}s";

    protected bool ShowsSenders(SearchResults results) => SendersAreSignatures ? results.HasSenders : Authors.Count > 0;

    /// <summary>Puts <paramref name="days"/> into the text form's date range and runs the text search again.</summary>
    public void RunTextWithin(SearchedDays days) => Warn(Search.RunTextWithin(days, Messages, ToView));

    /// <summary>Runs a search of a pane the caller adds, into its own results.</summary>
    public void Run(SearchResults results, MessagesSearchOptions options) => Warn(Search.Run(results, options, Messages, ToView));

    protected void OnFinishTextSearch() => Warn(Search.RunText(Messages, ToView));

    protected void OnFinishMediaSearch() => Warn(Search.RunMedia(Messages, ToView));

    protected void OnSearchTabChanged(string _) => Search.ContextPanel.Close();

    private void Warn(string? problem)
    {
        if (problem is not null)
            _ = NotifyAsync(problem, AntDesign.NotificationType.Warning, key: RegexSearchErrorText.NotificationKey);
    }
}
