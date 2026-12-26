using Microsoft.Playwright;

using System.Globalization;
using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>The Cache page: a tab per store of the cache with the count of its entries, and a button that clears one.</summary>
public static partial class CachePage
{
    public const string Route = "/cache-management";

    /// <summary>The store that keeps the pages of private chats' history.</summary>
    public const string PrivateMessages = "Messages";

    /// <summary>Opens the page and reads how many entries the store's tab counts.</summary>
    public static async Task<int> EntriesAsync(IPage page, string store)
    {
        ArgumentNullException.ThrowIfNull(page);

        await BlazorCircuit.OpenAsync(page, Route);
        var label = StoreLabel(page, store);
        await Expect(label).ToBeVisibleAsync();
        return int.Parse(Digits().Replace(await label.Locator(".ant-tag").InnerTextAsync(), string.Empty), CultureInfo.InvariantCulture);
    }

    /// <summary>Clears the store from its tab, through the question the page asks first, and waits until it counts none.</summary>
    public static async Task ClearAsync(IPage page, string store)
    {
        ArgumentNullException.ThrowIfNull(page);

        var label = StoreLabel(page, store);
        await label.ClickAsync();
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = $"Clear {store}", Exact = true }).ClickAsync();
        await page.Locator(".ant-popover:not(.ant-popover-hidden)").GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Clear", Exact = true }).ClickAsync();
        await Expect(label.Locator(".ant-tag")).ToHaveTextAsync("0");
    }

    // The label is the store's name followed by its count.
    private static ILocator StoreLabel(IPage page, string store) =>
        page.Locator(".diag-tab-label").Filter(new LocatorFilterOptions { HasTextRegex = new Regex($@"^\s*{Regex.Escape(store)}\s*[\d,]+\s*$", RegexOptions.None, TimeSpan.FromSeconds(1)) });

    [GeneratedRegex(@"[^\d]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Digits();
}
