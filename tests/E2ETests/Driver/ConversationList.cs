using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Invariants;

using System.Text.RegularExpressions;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>A list page of chats: private chats, bots, groups or channels.</summary>
public static partial class ConversationList
{
    private const int OpenAttempts = 3;
    private const float LeaveListTimeoutMilliseconds = 10_000;

    public static ILocator Row(IPage page, string name)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator("tr.ant-table-row").Filter(new LocatorFilterOptions { Has = page.Locator($"td[data-label=\"Name\"]:text-is(\"{name}\")") });
    }

    public static ILocator Cell(ILocator row, string column)
    {
        ArgumentNullException.ThrowIfNull(row);

        return row.Locator($"td[data-label=\"{column}\"]");
    }

    /// <summary>The button of a list whose messenger can be asked for the list anew.</summary>
    public static ILocator RefreshButton(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator(".dialogs-toolbar button").Filter(new LocatorFilterOptions { HasText = "Refresh" });
    }

    /// <summary>The item of the refresh button's menu that asks for the list anew and keeps the photos.</summary>
    public static ILocator RefreshItem(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator(".ant-dropdown:not(.ant-dropdown-hidden) .ant-dropdown-menu-item")
            .Filter(new LocatorFilterOptions { HasTextRegex = OnlyRefresh() });
    }

    /// <summary>Asks for the list anew from the refresh button's menu.</summary>
    public static async Task RefreshAsync(IPage page)
    {
        await RefreshButton(page).ClickAsync();
        await RefreshItem(page).ClickAsync();
    }

    public static ILocator OpenButton(ILocator row)
    {
        ArgumentNullException.ThrowIfNull(row);

        return row.Locator("button.open-conversation");
    }

    /// <summary>Opens the row's chat by its button and waits until the page leaves the list. A click can be lost while
    /// the list draws itself again, so the list is let settle first and the button is pressed again while the page
    /// stays on the list.</summary>
    public static async Task OpenAsync(IPage page, ILocator row)
    {
        ArgumentNullException.ThrowIfNull(page);

        var list = new Uri(page.Url).AbsolutePath;
        bool LeftList(string url) => new Uri(url).AbsolutePath != list;

        for (var attempt = 1; ; attempt++)
        {
            await PageCheck.SettleAsync(page);
            if (LeftList(page.Url))
                return;

            await OpenButton(row).ClickAsync();
            try
            {
                await page.WaitForURLAsync(LeftList, new PageWaitForURLOptions { Timeout = LeaveListTimeoutMilliseconds });
                return;
            }
            catch (TimeoutException) when (attempt < OpenAttempts)
            {
                // The click was lost: press again.
            }
        }
    }

    [GeneratedRegex(@"^\s*Refresh\s*$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex OnlyRefresh();
}
