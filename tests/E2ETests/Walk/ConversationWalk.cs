using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;
using MultiMessengerAnalytics.TestData.Scenario;

namespace MultiMessengerAnalytics.E2ETests.Walk;

/// <summary>The walk of one chat's statistics: every tab, and for a subject walked in depth every switch inside each
/// tab and every tab opened again by its address.</summary>
internal static class ConversationWalk
{
    /// <param name="messenger">The session's messenger, the only one the pages may name.</param>
    /// <param name="absentTabs">The tabs, by their path, the session's source tells nothing for: none of them, nor a
    /// sub-tab under one, may stand in the strip.</param>
    /// <param name="open">Opens the chat's statistics; by default by the address of the chat's id in the world, which
    /// only a source that keeps the world's ids knows.</param>
    /// <returns>The check, to assert once the walk is over.</returns>
    public static async Task<PageCheck> EveryTabAsync(
        IAppPage app,
        string scope,
        Chat chat,
        bool inDepth,
        string messenger,
        IReadOnlyCollection<string>? absentTabs = null,
        Func<IPage, Task>? open = null)
    {
        var check = new PageCheck(app, scope, messenger);
        var walk = new TabWalk(app.Page, check);
        await check.RunAsync(
            async () =>
            {
                await (open ?? (page => BlazorCircuit.OpenAsync(page, WalkSubjects.StatisticsRoute(chat))))(app.Page);
                var tabs = await walk.EveryTabAsync(chat.Name, withSwitches: inDepth);
                foreach (var tab in tabs.Where(tab => (absentTabs ?? []).Any(absent => tab.IsUnder(absent))))
                    check.Record(new Violation(Invariant.Tabs, $"{chat.Name} › {tab.Name}", "the source tells nothing this tab shows"));

                if (inDepth)
                    await walk.ByAddressAsync(chat.Name, tabs);
            },
            () => walk.Where);
        return check;
    }

    public static Task<PageCheck> OfSmallWorldAsync(IAppPage app, string subject) => EveryTabAsync(
        app,
        $"conversation:{subject}",
        WalkSubjects.ChatOf(WalkSubjects.SmallWorld, subject),
        WalkSubjects.IsWalkedInDepth(subject),
        WalkSubjects.Messenger);
}
