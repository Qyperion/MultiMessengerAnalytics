using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Models;

using Icon = Rocket.Surgery.Blazor.FontAwesome6.Icon;

namespace MultiMessengerAnalytics.Application.Components.Visual;

public class SentenceRowsComponent<TSentence> : ComponentBase where TSentence : Sentence
{
    [Parameter, EditorRequired] public IReadOnlyList<TSentence> Sentences { get; set; } = [];

    // EditorRequired: every caller passes both.
    [Parameter, EditorRequired] public Func<TSentence, Icon> IconOf { get; set; } = default!;

    /// <summary>Its element carries <c>sentence-rows__subject</c> for the shared weight.</summary>
    [Parameter, EditorRequired] public RenderFragment<SentenceSubject<TSentence>> Subject { get; set; } = default!;

    [Parameter] public RenderFragment<TSentence>? TextEnd { get; set; }

    [Parameter] public RenderFragment<TSentence>? RowEnd { get; set; }

    protected RenderFragment SubjectOf(TSentence sentence, SentenceFragment fragment) => Subject(new(sentence, fragment));
}

public sealed record SentenceSubject<TSentence>(TSentence Sentence, SentenceFragment Fragment) where TSentence : Sentence;
