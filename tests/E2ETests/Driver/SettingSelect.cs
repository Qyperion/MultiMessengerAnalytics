using Microsoft.Playwright;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>A picker of a setting row, as Settings and the first-run dialog show it.</summary>
public static class SettingSelect
{
    public const string TimeZone = "Time zone";

    public const string RegionalFormat = "Regional format";

    public const string DayStart = "Day starts at";

    private const int OpenAttempts = 3;
    private const float OpenTimeoutMilliseconds = 5_000;

    public static ILocator Of(IPage page, string title)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator($".setting-row:has(.setting-row__label > span:text-is(\"{title}\")) .ant-select");
    }

    /// <param name="search">Typed into the picker's search first; null for a picker without a search.</param>
    /// <param name="option">The option's whole text; null takes the first option holding <paramref name="search"/>.</param>
    public static async Task PickAsync(IPage page, ILocator select, string? search, string? option)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(select);

        var wanted = option ?? search ?? throw new ArgumentException("Name the option or what to search for.", nameof(option));
        await OpenAsync(page, select);
        if (search is not null)
            await select.Locator("input").FillAsync(search);

        // The list narrows to the search a moment after it is typed, so the option is waited for by its text.
        var options = page.Locator(".ant-select-dropdown:not(.ant-select-dropdown-hidden)").GetByRole(AriaRole.Option);
        var choice = option is null
            ? options.Filter(new LocatorFilterOptions { HasText = search }).First
            : options.And(page.Locator($"[aria-label=\"{option}\"]")).First;
        await choice.ClickAsync();
        await Expect(select).ToContainTextAsync(wanted);
    }

    // The picker hears a click only once its script has taken it over, a moment after it is drawn, so it is clicked again
    // while its list stays closed.
    private static async Task OpenAsync(IPage page, ILocator select)
    {
        var opened = select.And(page.Locator(".ant-select-open"));
        for (var attempt = 1; ; attempt++)
        {
            await select.ClickAsync();
            try
            {
                await opened.WaitForAsync(new LocatorWaitForOptions { Timeout = OpenTimeoutMilliseconds });
                return;
            }
            catch (TimeoutException) when (attempt < OpenAttempts)
            {
                // The click was not heard yet: click again.
            }
        }
    }
}
