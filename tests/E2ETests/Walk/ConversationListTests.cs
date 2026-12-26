using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;
using MultiMessengerAnalytics.TestData.Worlds;

using System.Text.RegularExpressions;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Walk;

public partial class ConversationListTests(SessionPage<CrowdedListsSession> app) : E2ETest(app), IClassFixture<SessionPage<CrowdedListsSession>>
{
    /// <summary>The rows a list shows on a page.</summary>
    private const int PageSize = 10;

    public static TheoryData<string, string, string> Lists => new()
    {
        { "/dialogs", CrowdedLists.PartnerName(2), "Messages" },
        { "/bots", "Helper 03", "Messages" },
        { "/groups", "Circle 03", "Messages" },
        { "/channels", "Bulletin 03", "Posts" },
    };

    [E2ETheory]
    [MemberData(nameof(Lists))]
    public async Task AList_FindsAChatByName_SortsByAColumn_AndShowsItsNextPage(string route, string name, string countColumn)
    {
        // Arrange
        var check = new PageCheck(App, $"list:{route}");
        var where = route;
        var rows = Page.Locator("tr.ant-table-row");
        var search = Page.Locator("input.table-search");
        var counts = Page.Locator("thead th").Filter(new LocatorFilterOptions { HasText = countColumn });

        // Act
        await check.RunAsync(
            async () =>
            {
                await BlazorCircuit.OpenAsync(Page, route);
                await Expect(rows).ToHaveCountAsync(PageSize);
                await check.CheckAsync(where);

                await search.FillAsync(name);
                await search.PressAsync("Enter");
                await Expect(rows).ToHaveCountAsync(1);
                await Expect(rows.First).ToContainTextAsync(name);
                await check.CheckAsync(where = $"{route} › search “{name}”");
                await search.FillAsync(string.Empty);
                await search.PressAsync("Enter");
                await Expect(rows).ToHaveCountAsync(PageSize);

                await counts.ClickAsync();
                await Expect(counts).ToHaveClassAsync(Sorted());
                await check.CheckAsync(where = $"{route} › sorted by {countColumn.ToLowerInvariant()}");

                await Page.Locator(".ant-pagination-next").ClickAsync();
                await Expect(rows).ToHaveCountAsync(CrowdedLists.ChatsOfEachKind - PageSize);
                await check.CheckAsync(where = $"{route} › the next page");
            },
            () => where);

        // Assert
        check.AssertClean();
    }

    [GeneratedRegex(@"\bant-table-column-sort\b", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Sorted();
}
