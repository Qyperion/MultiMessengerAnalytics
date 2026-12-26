using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Invariants;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>The dialog a new session opens with: time and format, then the statistics view. A sign-in that joins an
/// account kept before opens none.</summary>
public static class FirstRunDialog
{
    public static async Task CompleteIfAskedAsync(IPage page, FirstRunChoices choices)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(choices);

        // The live frame puts the dialog on the page no later than it fills its menu, so once the menu is there a dialog
        // not there is not coming. One that is there stays hidden until its script answers, which on a busy machine
        // takes longer than the page needs to look settled.
        await Expect(AppShell.HomeGreeting(page)).ToBeVisibleAsync();
        await BlazorCircuit.WaitUntilInteractiveAsync(page);
        await Expect(AppShell.MenuItem(page, "Home")).ToBeVisibleAsync();
        await PageCheck.SettleAsync(page);
        var dialog = page.Locator(".first-run-setup");
        if (await dialog.CountAsync() == 0)
            return;

        await Expect(dialog).ToBeVisibleAsync();
        await SettingSelect.PickAsync(page, SettingSelect.Of(page, SettingSelect.TimeZone), choices.TimeZone, option: null);
        await SettingSelect.PickAsync(page, SettingSelect.Of(page, SettingSelect.RegionalFormat), choices.RegionalFormat, option: choices.RegionalFormat);
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Continue", Exact = true }).ClickAsync();

        var view = choices.SimpleView ? "Simple" : "Full";
        await page.Locator($".view-mode-choice__card:has(.view-mode-choice__name:text-is(\"{view}\"))").ClickAsync();
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Done", Exact = true }).ClickAsync();

        // A new regional format reloads the page, and the dialog stays until the reload: once it is gone, the page
        // that answers is the one to go on with.
        await Expect(dialog).ToBeHiddenAsync();
        await BlazorCircuit.WaitUntilInteractiveAsync(page);
    }
}
