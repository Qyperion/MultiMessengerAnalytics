using BlazorECharts.Options;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;

namespace MultiMessengerAnalytics.Application.Components.Charts;

/// <summary>Built from the raw sessions: <c>ConversationFlowStatistics</c> keeps only per-user aggregates.</summary>
public class ConversationSankeyComponent : ComponentBase
{
    [Parameter, EditorRequired] public IReadOnlyList<DialogSession> Sessions { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyDictionary<string, string> UserNames { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyDictionary<string, string> UserColors { get; set; } = default!;

    /// <summary>The members drawn on their own, in this order from the top on both sides; every other member of a side
    /// folds into one "Others" node under them.</summary>
    [Parameter, EditorRequired] public IReadOnlyList<string> ShownMemberIds { get; set; } = default!;

    public const int ChartHeightPx = ChartHeights.FullWidth;

    protected static readonly string ChartHeight = CssPx.Of(ChartHeightPx);

    protected ChartOptions? Options { get; private set; }

    private readonly ReferenceCached<
        (IReadOnlyList<DialogSession> Sessions, IReadOnlyDictionary<string, string> Names, IReadOnlyDictionary<string, string> Colors,
            IReadOnlyList<string> ShownMemberIds),
        ChartOptions?> _options = new();

    private const string OthersKey = "";

    protected override void OnParametersSet() =>
        Options = _options.Get((Sessions, UserNames, UserColors, ShownMemberIds), _ => Build());

    private ChartOptions? Build()
    {
        var shown = ShownMemberIds.ToHashSet(StringComparer.Ordinal);
        var transitions = CountTransitions(Sessions, shown);
        if (transitions.Count == 0)
            return null;

        var folded = FoldedMembers(Sessions, shown);
        var nodes = BuildNodes(transitions, folded);
        var links = BuildLinks(transitions, folded);
        return new ChartOptions
        {
            Tooltip = new TooltipOption { Trigger = "item", TriggerOn = "mousemove", ValueFormatter = ChartCallbacks.RegionalValue },
            Series = new SankeySeriesOption
            {
                Left = 20,
                Right = 20,
                Top = EChartSaving.ButtonHeightPx,
                Bottom = 20,
                NodeWidth = 18,
                NodeGap = 16,
                // Left to its passes, ECharts moves the nodes about to shorten the bands and leaves the two sides in
                // different orders.
                LayoutIterations = 0,
                Emphasis = new SankeyEmphasisOption { Focus = "adjacency" },
                Data = [.. nodes],
                Links = links,
                LineStyle = new SankeyEdgeStyleOption { Color = "gradient", Opacity = 0.45, Curveness = 0.5 },
                Label = new SeriesLabelOption { Color = ChartNeutrals.FlowLabel, FontSize = 12 },
                // Revivers label inward-left so the right column's names don't clip.
                Levels =
                [
                    new SankeyLevelOption { Depth = 0, Label = new SeriesLabelOption { Position = "right" } },
                    new SankeyLevelOption { Depth = 1, Label = new SeriesLabelOption { Position = "left" } },
                ],
                ItemStyle = new ItemStyleOption { BorderWidth = 0 },
            },
        };
    }

    private static Dictionary<(string Closer, string Starter), int> CountTransitions(
        IReadOnlyList<DialogSession> sessions, HashSet<string> shown)
    {
        var transitions = new Dictionary<(string Closer, string Starter), int>();
        for (int i = 0; i < sessions.Count - 1; i++)
        {
            (string Closer, string Starter) key = (KeyOf(sessions[i].CloserUserId, shown), KeyOf(sessions[i + 1].StarterUserId, shown));
            transitions.TryGetValue(key, out var count);
            transitions[key] = count + 1;
        }

        return transitions;
    }

    private static string KeyOf(string userId, HashSet<string> shown) => shown.Contains(userId) ? userId : OthersKey;

    private static (HashSet<string> Closers, HashSet<string> Starters) FoldedMembers(IReadOnlyList<DialogSession> sessions, HashSet<string> shown)
    {
        var closers = new HashSet<string>(StringComparer.Ordinal);
        var starters = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < sessions.Count - 1; i++)
        {
            if (!shown.Contains(sessions[i].CloserUserId))
                closers.Add(sessions[i].CloserUserId);
            if (!shown.Contains(sessions[i + 1].StarterUserId))
                starters.Add(sessions[i + 1].StarterUserId);
        }

        return (closers, starters);
    }

    private List<SankeyNodeItemOption?> BuildNodes(
        Dictionary<(string Closer, string Starter), int> transitions, (HashSet<string> Closers, HashSet<string> Starters) folded)
    {
        var shownColors = ShownColors();
        var nodes = new List<SankeyNodeItemOption?>();
        foreach (var key in InShownOrder(transitions.Keys.Select(k => k.Closer).Distinct()))
            nodes.Add(new SankeyNodeItemOption { Name = CloserNode(key, folded.Closers), ItemStyle = new StaticItemStyleOption { Color = ColorOf(key, shownColors) } });
        foreach (var key in InShownOrder(transitions.Keys.Select(k => k.Starter).Distinct()))
            nodes.Add(new SankeyNodeItemOption { Name = StarterNode(key, folded.Starters), ItemStyle = new StaticItemStyleOption { Color = ColorOf(key, shownColors) } });
        return nodes;
    }

    private IEnumerable<string> InShownOrder(IEnumerable<string> keys)
    {
        var present = keys.ToHashSet(StringComparer.Ordinal);
        return ShownMemberIds.Append(OthersKey).Where(present.Contains);
    }

    /// <summary>A shown member the legend folds takes an outside-legend shade, as wherever a group draws such a
    /// member on its own.</summary>
    private Dictionary<string, string> ShownColors()
    {
        var colors = UserColorsPalette.ShownMemberColors(UserColors, [.. ShownMemberIds]);
        return ShownMemberIds
            .Select((id, index) => (Id: id, Color: colors[index]))
            .ToDictionary(entry => entry.Id, entry => entry.Color, StringComparer.Ordinal);
    }

    private SankeyEdgeItemOption?[] BuildLinks(
        Dictionary<(string Closer, string Starter), int> transitions, (HashSet<string> Closers, HashSet<string> Starters) folded) =>
    [
        .. transitions.Select(entry => new SankeyEdgeItemOption
        {
            Source = CloserNode(entry.Key.Closer, folded.Closers),
            Target = StarterNode(entry.Key.Starter, folded.Starters),
            Value = entry.Value,
        }),
    ];

    private string CloserNode(string key, HashSet<string> folded) => $"Closed: {NameOf(key, folded)}";

    private string StarterNode(string key, HashSet<string> folded) => $"Revived: {NameOf(key, folded)}";

    // The sides fold apart, and "Others (1)" would only hide a name.
    private string NameOf(string key, HashSet<string> folded) =>
        key != OthersKey ? MemberDisplayName.FromMap(UserNames, key)
        : folded.Count == 1 ? MemberDisplayName.FromMap(UserNames, folded.Single())
        : GroupPresentationContext.OthersLabel(folded.Count);

    private static string ColorOf(string key, Dictionary<string, string> shownColors) =>
        shownColors.GetValueOrDefault(key, UserColorsPalette.Others);
}
