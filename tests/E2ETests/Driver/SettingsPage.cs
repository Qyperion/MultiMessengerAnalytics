using Microsoft.Playwright;

using System.Globalization;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>The Settings page, whose switches save as they turn.</summary>
public static class SettingsPage
{
    public const string Route = "/settings";

    public const string KeepDownloadedData = "Keep downloaded data on this computer";

    public const string FindWhoReacted = "Find out who reacted in groups";

    public const string LoadingExtras = "Loading page extras";

    public const string DebugTab = "Show Debug tab on the statistics page";

    /// <summary>Opens Settings and turns the switch of the row to the side asked, waiting until the save has turned it.</summary>
    public static async Task SetSwitchAsync(IPage page, string title, bool on)
    {
        ArgumentNullException.ThrowIfNull(page);

        await BlazorCircuit.OpenAsync(page, Route);
        await TurnAsync(page, title, on);
    }

    /// <summary>Turns the switch of the row on the Settings page already open.</summary>
    public static async Task TurnAsync(IPage page, string title, bool on)
    {
        var toggle = SwitchOf(page, title);
        if (await toggle.GetAttributeAsync("aria-checked") == CheckedValue(on))
            return;

        await toggle.ClickAsync();
        await ExpectSwitchAsync(page, title, on);
    }

    public static Task ExpectSwitchAsync(IPage page, string title, bool on) =>
        Expect(SwitchOf(page, title)).ToHaveAttributeAsync("aria-checked", CheckedValue(on));

    private static ILocator SwitchOf(IPage page, string title)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator($".setting-row:has(.setting-row__label > span:text-is(\"{title}\")) .setting-row__head button.ant-switch");
    }

    private static string CheckedValue(bool on) => on ? "true" : "false";

    /// <summary>Opens Settings and moves the start of the statistics day, waiting until it is saved.</summary>
    public static Task SetDayStartAsync(IPage page, int hour) =>
        ChooseAsync(page, SettingSelect.DayStart, search: null, ClockHour(hour), "Statistics settings saved.");

    /// <summary>Opens Settings and picks the time zone, waiting until it is saved.</summary>
    /// <param name="search">Typed into the picker's search.</param>
    /// <param name="option">The zone's whole name; null takes the first zone the search finds.</param>
    public static Task SetTimeZoneAsync(IPage page, string search, string? option = null) =>
        ChooseAsync(page, SettingSelect.TimeZone, search, option, "Time zone saved.");

    /// <summary>Opens Settings and picks the regional format by its whole name, waiting for the page the change reloads.</summary>
    public static async Task SetRegionalFormatAsync(IPage page, string format)
    {
        ArgumentNullException.ThrowIfNull(page);

        await BlazorCircuit.OpenAsync(page, Route);
        var select = SettingSelect.Of(page, SettingSelect.RegionalFormat);
        if (await IsChosenAsync(select, format))
            return;

        // The change reloads the page to the same address: a mark left on the old page is gone from the new one.
        await page.EvaluateAsync("() => { window.__beforeFormatChange = true; }");
        await SettingSelect.PickAsync(page, select, format, format);
        await page.WaitForFunctionAsync("() => !window.__beforeFormatChange");
        await BlazorCircuit.WaitUntilInteractiveAsync(page);
        await Expect(SettingSelect.Of(page, SettingSelect.RegionalFormat)).ToContainTextAsync(format);
    }

    public static string ClockHour(int hour) => hour.ToString("00", CultureInfo.InvariantCulture) + ":00";

    // Each change starts from a fresh Settings page, so the notice waited for is the one this change raised.
    private static async Task ChooseAsync(IPage page, string title, string? search, string? option, string savedNotice)
    {
        ArgumentNullException.ThrowIfNull(page);

        await BlazorCircuit.OpenAsync(page, Route);
        var select = SettingSelect.Of(page, title);
        if (option is not null && await IsChosenAsync(select, option))
            return;

        await SettingSelect.PickAsync(page, select, search, option);
        await Expect(page.Locator(".ant-notification-notice", new PageLocatorOptions { HasText = savedNotice })).ToBeVisibleAsync();
    }

    private static async Task<bool> IsChosenAsync(ILocator select, string option) =>
        (await select.Locator(".ant-select-selection-item").InnerTextAsync()).Trim() == option;
}
