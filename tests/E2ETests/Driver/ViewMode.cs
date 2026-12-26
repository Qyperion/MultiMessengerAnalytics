using Microsoft.Playwright;

using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>The statistics view of the session, Simple or Full, from the switch in the top bar. It is a setting of the
/// session, so a test that changes it puts it back.</summary>
public static partial class ViewMode
{
    /// <summary>Chooses the view and reopens the page, which then draws its tabs in it from the start.</summary>
    public static async Task ChooseAsync(IPage page, bool simple)
    {
        ArgumentNullException.ThrowIfNull(page);

        var option = page.Locator(".view-mode-switch .ant-radio-button-wrapper")
            .Filter(new LocatorFilterOptions { HasText = simple ? "Simple" : "Full" });
        if (!await option.EvaluateAsync<bool>("option => option.classList.contains('ant-radio-button-wrapper-checked')"))
        {
            await option.ClickAsync();
            // The switch turns only once the setting is saved.
            await Expect(option).ToHaveClassAsync(Checked());
        }

        await BlazorCircuit.OpenAsync(page, new Uri(page.Url).PathAndQuery);
    }

    [GeneratedRegex(@"\bant-radio-button-wrapper-checked\b", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Checked();
}
