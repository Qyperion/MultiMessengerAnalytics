using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;

namespace MultiMessengerAnalytics.Application.Components.Visual;

/// <summary>Deliberately a thinner sibling of <see cref="GroupBreakdownTable"/>, whose highlight cascade and "Others"
/// fold are participant-only.</summary>
public class PostBreakdownTableComponent : ComponentBase
{
    [Parameter, EditorRequired] public IReadOnlyList<PostProjection> Posts { get; set; } = [];

    [Parameter, EditorRequired] public string EmptyDescription { get; set; } = "";

    [Parameter] public bool ShowComments { get; set; } = true;

    /// <summary>Views and forwards; a provider without post counters has neither.</summary>
    [Parameter] public bool ShowCounters { get; set; } = true;

    [Parameter, EditorRequired] public PostRanking RankedBy { get; set; }

    private const string RankedColumnClass = "ranked-column";

    protected string? ColumnClass(PostRanking counter) => counter == RankedBy ? RankedColumnClass : null;

    protected bool HasRows => Posts.Count > 0;

    protected const string ViralityTitle = "Forwards ÷ views";

    /// <summary>The share the virality ranking orders by, beside the two counters it divides.</summary>
    protected bool ShowsVirality => ShowCounters && RankedBy == PostRanking.Virality;

    protected static string ViralityText(PostProjection post) =>
        post.Virality is { } virality ? NumberFormat.Percent(virality) : Placeholder.Missing;

    /// <summary>1-based; <see cref="Posts"/> come already ordered.</summary>
    protected IReadOnlyList<RankedPost> RankedRows => Posts.Select((post, index) => new RankedPost(index + 1, post)).ToList();

    protected static string Compact(int? value) => value.HasValue ? NumberFormat.CompactInColumn(value.Value) : Placeholder.Missing;

    protected static string Integer(int value) => NumberFormat.Integer(value);

    protected sealed record RankedPost(int Rank, PostProjection Post);
}
