using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;
using MultiMessengerAnalytics.TestData.Scenario;

using System.Text.RegularExpressions;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Walk;

/// <summary>The ways into a chat's statistics besides its tabs: a member's address, the simple view, message search.</summary>
public partial class ConversationViewTests(SessionPage<SmallWorldSession> app) : E2ETest(app), IClassFixture<SessionPage<SmallWorldSession>>
{
    private const int ShortestSearchWord = 6;

    private static Chat RichChat => WalkSubjects.ChatOf(WalkSubjects.SmallWorld, WalkSubjects.RichChat);

    [E2EFact]
    public async Task AMembersAddress_OpensTheirProfile()
    {
        // Arrange
        var check = new PageCheck(App, "member");
        var group = WalkSubjects.StatisticsRoute(WalkSubjects.ChatOf(WalkSubjects.SmallWorld, WalkSubjects.LargeGroup));
        var where = $"{WalkSubjects.LargeGroup} › a member's profile";

        // Act
        await check.RunAsync(
            async () =>
            {
                await BlazorCircuit.OpenAsync(Page, $"{group}?tab=members&sub=membersRoster");
                await StatTree.WaitUntilShownAsync(Page);
                var member = Page.Locator("a[href*='member=']").Last;
                var (name, address) = (await member.InnerTextAsync(), await member.GetAttributeAsync("href") ?? string.Empty);

                await BlazorCircuit.OpenAsync(Page, address);
                await StatTree.WaitUntilShownAsync(Page);
                await check.CheckAsync(where);
                await Expect(Page.Locator(".ant-tabs-tabpane-active .ant-tabs-tabpane-active")).ToContainTextAsync(name);
                if (!(await StatTree.ReadAsync(Page)).OpenPath.SequenceEqual(["Members", "Profile"]))
                    check.Record(new Violation(Invariant.Address, where, $"{address} did not open Members › Profile"));
            },
            () => where);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task TheSimpleView_ShowsOneRowOfTabs_AndATabOutsideItJoinsTheRowAsAGuest()
    {
        // Arrange
        var check = new PageCheck(App, "simple view");
        var walk = new TabWalk(Page, check);
        var route = WalkSubjects.StatisticsRoute(RichChat);
        var subject = $"{WalkSubjects.RichChat} in the simple view";

        // Act
        await check.RunAsync(
            async () =>
            {
                await BlazorCircuit.OpenAsync(Page, route);
                await ViewMode.ChooseAsync(Page, simple: true);
                try
                {
                    var row = await walk.EveryTabAsync(subject, withSwitches: false);

                    await BlazorCircuit.OpenAsync(Page, $"{route}?tab=text&sub=questions");
                    await StatTree.WaitUntilShownAsync(Page);
                    var tree = await StatTree.ReadAsync(Page);
                    await check.CheckAsync($"{subject} › a tab outside the row");
                    if (tree.Sub is not null || tree.Top.Count != row.Count + 1 || !tree.OpenPath.Single().EndsWith("Questions", StringComparison.Ordinal))
                    {
                        check.Record(new Violation(Invariant.Address, subject,
                            $"Text › Questions opened “{string.Join(" › ", tree.OpenPath)}” in a row of {tree.Top.Count} tabs after {row.Count}"));
                    }
                }
                finally
                {
                    await ViewMode.ChooseAsync(Page, simple: false);
                }
            },
            () => walk.Where);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task MessageSearch_FindsAWordOfTheChat_AndARowOpensItsConversation()
    {
        // Arrange
        var check = new PageCheck(App, "message search");
        var word = RichChat.Messages.SelectMany(message => Word().Matches(message.Text)).Select(match => match.Value)
            .First(candidate => candidate.Length >= ShortestSearchWord);
        var where = $"{WalkSubjects.RichChat} › Message search for “{word}”";

        // Act
        await check.RunAsync(
            async () =>
            {
                await BlazorCircuit.OpenAsync(Page, $"{WalkSubjects.StatisticsRoute(RichChat)}?tab=messagesSearching");
                await StatTree.WaitUntilShownAsync(Page);
                var results = Page.Locator(".ant-tabs-tabpane-active tr.ant-table-row");
                await Page.GetByPlaceholder("Any text").FillAsync(word);
                await Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Search messages" }).ClickAsync();
                await Expect(results.First).ToContainTextAsync(word, new LocatorAssertionsToContainTextOptions { IgnoreCase = true });
                await check.CheckAsync(where);

                await results.First.Locator(".message-context-link").ClickAsync();
                var panel = Page.Locator(".message-context-drawer .ant-drawer-body");
                await Expect(panel).ToContainTextAsync(word, new LocatorAssertionsToContainTextOptions { IgnoreCase = true });
                await check.CheckAsync($"{where} › the conversation panel");
            },
            () => where);

        // Assert
        check.AssertClean();
    }

    [GeneratedRegex(@"\p{L}+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Word();
}
