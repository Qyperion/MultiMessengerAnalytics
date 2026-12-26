using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;

namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>One card for a network of members, drawn as a chord diagram or as a graph; the member scope holds across
/// the two.</summary>
public class InteractionNetworkViewComponent : ComponentBase
{
    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    [Parameter, EditorRequired] public IReadOnlyList<InteractionEdge> Edges { get; set; } = default!;

    [Parameter, EditorRequired] public IReadOnlyDictionary<string, int> NodeWeights { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyDictionary<string, string> UserNames { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyDictionary<string, string> UserColors { get; set; } = default!;

    /// <summary>A count with its noun, "5 replies".</summary>
    [Parameter, EditorRequired] public Func<int, string> CountText { get; set; } = default!;

    /// <summary>The note under the chord, told whether the busiest members alone are drawn.</summary>
    [Parameter, EditorRequired] public Func<bool, string> ChordReading { get; set; } = default!;
    [Parameter, EditorRequired] public string GraphReading { get; set; } = default!;
    [Parameter, EditorRequired] public string EmptyText { get; set; } = default!;

    /// <summary>True when an edge joins two members without running from one to the other; each pair then comes as
    /// one edge.</summary>
    [Parameter] public bool Undirected { get; set; }

    /// <summary>What a member did with the interactions that run from them, as the chord's member tooltip says it.</summary>
    [Parameter] public string OutgoingVerb { get; set; } = InteractionChordComponent.SentVerb;

    /// <summary>Null when there is no edge to draw.</summary>
    protected InteractionNetworkSelection? Network { get; private set; }

    /// <summary>Null outside a conversation's statistics page.</summary>
    [CascadingParameter(Name = CascadeNames.CardViews)]
    public CardViews? PageCardViews { get; set; }

    private readonly CardViews _ownCardViews = new();

    private CardViews CardViews => PageCardViews ?? _ownCardViews;

    protected InteractionNetworkScope Scope
    {
        get => CardViews.Get(CardKey(nameof(Scope)), InteractionNetworkScope.TopMembers);
        private set => CardViews.Set(CardKey(nameof(Scope)), value);
    }

    protected InteractionNetworkLook Look
    {
        get => CardViews.Get(CardKey(nameof(Look)), InteractionNetworkLook.Chord);
        set => CardViews.Set(CardKey(nameof(Look)), value);
    }

    private string CardKey(string view) => CardViews.KeyOf(this, $"{Title}:{view}");

    protected static string TopMembersLabel => $"Top {StatisticsDisplayConstants.Interactions.GraphTopMembers} members";

    private object[]? _selectedFrom;

    // The charts redraw when they are handed a new selection, so an unrelated parent re-render keeps the old one.
    protected override void OnParametersSet()
    {
        object[] inputs = [Edges, NodeWeights];
        if (_selectedFrom is not null && _selectedFrom.SequenceEqual(inputs, ReferenceEqualityComparer.Instance))
            return;

        _selectedFrom = inputs;
        Select();
    }

    protected void ScopeChanged(InteractionNetworkScope scope)
    {
        Scope = scope;
        Select();
    }

    private void Select() =>
        Network = Edges.Count > 0 ? InteractionNetworkSelection.Of(Edges, NodeWeights, Scope) : null;
}
