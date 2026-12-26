using Microsoft.Playwright;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>What a page shows of a load that failed: a chat's loading page in place of its progress, and any page of the
/// chat list in an alert above its content. Both say why and offer to try again.</summary>
public static class LoadFailure
{
    public static ILocator Heading(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator(".loading-section h3");
    }

    public static ILocator Reason(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator(".loading-section h3 + p");
    }

    public static ILocator TryAgain(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator(".loading-section button").Filter(new LocatorFilterOptions { HasText = "Try again" });
    }

    public static ILocator ListLink(IPage page, string list)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator(".loading-section a").Filter(new LocatorFilterOptions { HasText = $"Open {list}" });
    }

    /// <summary>The alert of a chat list that could not be loaded.</summary>
    public static ILocator ListAlert(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.Locator(".failure-alert");
    }

    public static ILocator ListTryAgain(IPage page) =>
        ListAlert(page).Locator("button").Filter(new LocatorFilterOptions { HasText = "Try again" });
}
