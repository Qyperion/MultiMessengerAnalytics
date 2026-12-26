using Microsoft.Playwright;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>The frame around every page of a signed-in session.</summary>
public static class AppShell
{
    private const int ShortcutAttempts = 3;
    private const float FinderFocusTimeoutMilliseconds = 5_000;
    private const string FinderFocused = "() => document.activeElement?.matches('input.chat-finder__input') === true";

    /// <summary>The home page's greeting: shown once the session's provider has answered, which comes after the frame
    /// has decided whether to open the first-run dialog. The page drawn before the circuit starts has no greeting.</summary>
    public static ILocator HomeGreeting(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator(".home-profile__name");
    }

    public static ILocator MenuItem(IPage page, string title)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator(".ant-menu-item").Filter(new LocatorFilterOptions { Has = page.GetByText(title, new PageGetByTextOptions { Exact = true }) });
    }

    /// <summary>Opens the chat finder by its shortcut. The frame hears the shortcut only once its script has taken the
    /// page over, a moment after the frame is drawn, so the keys are pressed again while the finder has no focus.</summary>
    public static async Task OpenChatFinderAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        for (var attempt = 1; ; attempt++)
        {
            await page.Keyboard.PressAsync("Control+K");
            try
            {
                await page.WaitForFunctionAsync(FinderFocused, null, new PageWaitForFunctionOptions { Timeout = FinderFocusTimeoutMilliseconds });
                return;
            }
            catch (TimeoutException) when (attempt < ShortcutAttempts)
            {
                // The shortcut was not heard yet: press it again.
            }
        }
    }

    /// <summary>Picks the item of the account menu.</summary>
    public static async Task AccountMenuAsync(IPage page, string item)
    {
        ArgumentNullException.ThrowIfNull(page);

        await page.Locator(".session-switcher__trigger").ClickAsync();
        await page.Locator(".ant-dropdown-menu-item").Filter(new LocatorFilterOptions { HasText = item }).ClickAsync();
    }

    /// <summary>Signs out from the account menu and waits for the sign-in page to answer.</summary>
    public static async Task SignOutAsync(IPage page)
    {
        await AccountMenuAsync(page, "Sign out");
        await page.WaitForURLAsync(url => new Uri(url).AbsolutePath == SignInPage.Route);
        await BlazorCircuit.WaitUntilInteractiveAsync(page);
    }
}
