using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Domain.DataAnalysis;

using System.Reflection;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TabMatrix;

/// <summary>A tab that shows a view: a tab without sub-tabs, or a sub-tab, under the path the page's strips give it.</summary>
internal sealed record LeafTab(string Path, string Key, Type Component)
{
    public static IEnumerable<LeafTab> Of(IEnumerable<StatTabDefinition> tabs, Func<StatTabDefinition, string> titleOf) => tabs
        .SelectMany(tab => tab.Children.Count == 0
            ? [new LeafTab(titleOf(tab), tab.Key, tab.ComponentType!)]
            : tab.Children.Select(child => new LeafTab($"{titleOf(tab)} › {titleOf(child)}", child.Key, child.ComponentType!)));

    public static IEnumerable<string> KeysOf(IEnumerable<StatTabDefinition> tabs) =>
        tabs.SelectMany(tab => tab.Children.Select(child => child.Key).Prepend(tab.Key));
}

/// <summary>What went wrong with a tab, worded with the whole combination so a failure names the one case to run again.</summary>
/// <param name="Tab">The tab's path, with “(no cascades)” when it was rendered outside a statistics page.</param>
internal sealed record TabProblem(string Tab, string Shape, string Source, string Problem)
{
    public override string ToString() => $"{Tab} — {Shape} under “{Source}”: {Problem}";
}

/// <summary>Renders tabs for one conversation under one knowledge and collects every problem.</summary>
/// <param name="isDemo">Whether the tabs are the demo's, where a link to a page it has closed is a problem too.</param>
internal sealed class TabRenderMatrix(string shape, Knowledge knowledge, bool isDemo = false)
{
    private static readonly IReadOnlyList<string> ClosedInADemo =
        [.. DemoPages.Closed.SelectMany(page => page.GetCustomAttributes<RouteAttribute>()).Select(route => route.Template)];

    private readonly List<TabProblem> _problems = [];

    public IReadOnlyList<TabProblem> Problems => _problems;

    public void Add(string tab, string problem) => _problems.Add(new TabProblem(tab, shape, knowledge.Name, problem));

    /// <summary>The tabs to render: every one under a whole source, and under everything but one kind only those that read
    /// it, as nothing else can tell the two apart.</summary>
    public IEnumerable<LeafTab> ToRender(IEnumerable<LeafTab> offered) => knowledge.LeftOut is { } leftOut
        ? offered.Where(tab => (TabReads.Of(tab.Component) & Knowledges.WithRefinements(leftOut).ToDomain()) != SourceData.None)
        : offered;

    /// <summary>Renders the tab inside the page's cascades; under nothing and everything also without them, as outside a
    /// statistics page.</summary>
    public async Task RenderAsync(
        TabRenderHost host, LeafTab tab, IReadOnlyDictionary<string, object> parameters, IReadOnlyList<Cascade> cascades,
        Func<SourceData, bool> tells)
    {
        await RenderOnceAsync(host, tab, parameters, cascades, tells, tab.Path);
        if (knowledge.IsExtreme)
            await RenderOnceAsync(host, tab, parameters, [], tells, $"{tab.Path} (no cascades)");
    }

    private async Task RenderOnceAsync(
        TabRenderHost host, LeafTab tab, IReadOnlyDictionary<string, object> parameters, IReadOnlyList<Cascade> cascades,
        Func<SourceData, bool> tells, string where)
    {
        string markup;
        try
        {
            markup = await host.RenderAsync(tab.Component, parameters, cascades);
        }
        catch (Exception exception)
        {
            Add(where, $"throws {exception.GetType().Name}: {exception.Message}{Environment.NewLine}{exception.StackTrace}");
            return;
        }

        foreach (var problem in new RenderedTab(markup).Problems(tells))
            Add(where, problem);

        if (isDemo)
            foreach (var route in ClosedInADemo.Where(route => markup.Contains($"href=\"{route}", StringComparison.Ordinal)))
                Add(where, $"links to {route}, which the demo has closed");
    }
}
