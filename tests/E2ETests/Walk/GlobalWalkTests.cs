using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Walk;

// The run comes first: the other tests read the summaries it makes, and once every chat is summarized an import's
// picker has nothing left to start.
[TestMethodOrderer<MethodNameOrder>]
public class GlobalWalkTests(SessionPage<SmallWorldSession> app) : E2ETest(app), IClassFixture<SessionPage<SmallWorldSession>>
{
    /// <summary>The most chats the comparison card takes.</summary>
    private const int MostComparedChats = 5;

    [E2EFact]
    public async Task ARun_ReachesItsEnd_AndOpensTheStatistics()
    {
        // Arrange
        var check = new PageCheck(App, "global run", WalkSubjects.Messenger);
        var where = "Global › run";

        // Act
        await check.RunAsync(
            async () =>
            {
                await GlobalRun.RunAsync(Page, check);
                await check.CheckAsync(where = "Global › the statistics the run opened");
            },
            () => where);

        // Assert
        check.AssertClean();
    }

    [E2ETheory]
    [InlineData("private")]
    [InlineData("groups")]
    public async Task EveryTab_OfTheScope_HoldsTheInvariants(string scope)
    {
        // Arrange
        var check = new PageCheck(App, $"global:{scope}", WalkSubjects.Messenger);
        var walk = new TabWalk(Page, check);
        var subject = $"Global {scope}";

        // Act
        await check.RunAsync(
            async () =>
            {
                await GlobalRun.OpenAsync(Page, check, scope);
                var tabs = await walk.EveryTabAsync(subject, withSwitches: true);
                await walk.ByAddressAsync(subject, tabs);
            },
            () => walk.Where);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task ATileOfTheTreemap_OpensItsChat()
    {
        // Arrange
        var check = new PageCheck(App, "global treemap", WalkSubjects.Messenger);
        await GlobalRun.OpenAsync(Page, check, "private");
        var treemap = Page.Locator(".ant-card", new PageLocatorOptions { HasText = "Messages by chat" }).Locator("canvas");
        await Expect(treemap).ToBeVisibleAsync();
        await PageCheck.SettleAsync(Page);

        // Act
        await treemap.ClickAsync();

        // Assert
        await Page.WaitForURLAsync(url => new Uri(url).AbsolutePath.StartsWith("/dialogs/", StringComparison.Ordinal));
        check.AssertClean();
    }

    [E2EFact]
    public async Task TheAddress_OpensWhatItNames_AfterBackFromALinkedTab_AndForALinkToTheOtherScope()
    {
        // Arrange
        var check = new PageCheck(App, "global address", WalkSubjects.Messenger);
        var where = "Global › the first tab";
        var scope = Page.Locator(".global-stats-header__controls .ant-radio-button-wrapper-checked");

        // Act
        await check.RunAsync(
            async () =>
            {
                await GlobalRun.OpenAsync(Page, check, "private");
                await FollowAsync($"{GlobalRun.Statistics}?scope=private&tab=records");
                await StatTree.WaitUntilOpenAsync(Page, "Records");
                await check.CheckAsync(where = "Global › Records, by a link");

                await Page.GoBackAsync();
                await StatTree.WaitUntilOpenAsync(Page, "Overview");
                await check.CheckAsync(where = "Global › Back from Records");

                await FollowAsync($"{GlobalRun.Statistics}?scope=groups&tab=overTime");
                await Expect(scope).ToHaveTextAsync("Groups");
                await StatTree.WaitUntilOpenAsync(Page, "Over time");
                await check.CheckAsync(where = "Global › Groups, by a link");

                await Page.GoBackAsync();
                await Expect(scope).ToHaveTextAsync("Private chats");
                await StatTree.WaitUntilOpenAsync(Page, "Overview");
                await check.CheckAsync(where = "Global › Back from Groups");
            },
            () => where);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task TwoTabsClickedAtOnce_OpenTheSecond_AndThePageComesToRest()
    {
        // Arrange
        var check = new PageCheck(App, "global quick clicks", WalkSubjects.Messenger);
        var where = "Global › the first tab";

        // Act
        await check.RunAsync(
            async () =>
            {
                await GlobalRun.OpenAsync(Page, check, "private");
                var second = (await StatTree.ReadAsync(Page)).Top[2].Text;
                where = $"Global › {second}, clicked right after another tab";
                await Page.EvaluateAsync("() => { window.__e2e.clickTree(0, 1); window.__e2e.clickTree(0, 2); }");
                await StatTree.WaitUntilOpenAsync(Page, second);
                await check.CheckAsync(where);
                await StatTree.WaitUntilOpenAsync(Page, second);
            },
            () => where);

        // Assert
        check.AssertClean();
    }

    /// <summary>Follows a link of the page to this address: Blazor takes a click on any of them.</summary>
    private Task FollowAsync(string address) => Page.EvaluateAsync(
        """
        address => {
            const link = document.createElement("a");
            link.href = address;
            document.body.append(link);
            link.click();
            link.remove();
        }
        """,
        address);

    [E2EFact]
    public async Task TheComparisonCard_HoldsTheInvariants_WithTwoChatsAndWithFive()
    {
        // Arrange
        var check = new PageCheck(App, "global comparison");
        var where = "Global › Chats › Comparison";
        var card = Page.Locator(".compared-chats");
        var pickers = card.Locator(".compared-chats__pickers .ant-select");
        var add = card.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Add chat" });

        // Act
        await check.RunAsync(
            async () =>
            {
                await GlobalRun.OpenAsync(Page, check, "private");
                await BlazorCircuit.OpenAsync(Page, $"{GlobalRun.Statistics}?scope=private&tab=chats&sub=comparison");
                await Expect(pickers).ToHaveCountAsync(2);
                await check.CheckAsync(where = "Global › Chats › Comparison of two chats");

                for (var count = 3; count <= MostComparedChats; count++)
                {
                    await add.ClickAsync();
                    await Expect(pickers).ToHaveCountAsync(count);
                }

                await Expect(add).ToBeDisabledAsync();
                await check.CheckAsync(where = $"Global › Chats › Comparison of {MostComparedChats} chats");
            },
            () => where);

        // Assert
        check.AssertClean();
    }
}
