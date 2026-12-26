using Microsoft.Playwright;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>One browser for the test run; each test class opens its own context in it.</summary>
public sealed class AppBrowser : IAsyncLifetime
{
    /// <summary>A Playwright channel: <c>chrome</c> (the default) is the Chrome installed on the machine, <c>chromium</c>
    /// the build Playwright downloads.</summary>
    public const string ChannelVariable = "E2E_BROWSER_CHANNEL";

    /// <summary>Set to 1 to watch the browser.</summary>
    public const string HeadedVariable = "E2E_HEADED";

    private const string DefaultChannel = "chrome";

    // Statistics are computed after a page opens, so a figure may show some seconds after the page itself.
    private const float ExpectTimeoutMilliseconds = 20_000;

    // Left to itself, Playwright keeps each context's trace in a folder of the system's temp that it never deletes.
    private static readonly string TracesDirectory = Path.Combine(E2EPaths.Artifacts, "tracing");

    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public IBrowser Browser => _browser ?? throw new InvalidOperationException(E2ESwitch.SkipReason);

    public async ValueTask InitializeAsync()
    {
        if (!E2ESwitch.IsOn)
            return;

        Assertions.SetDefaultExpectTimeout(ExpectTimeoutMilliseconds);
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Channel = Environment.GetEnvironmentVariable(ChannelVariable) is { Length: > 0 } channel ? channel : DefaultChannel,
            Headless = !string.Equals(Environment.GetEnvironmentVariable(HeadedVariable), "1", StringComparison.Ordinal),
            TracesDir = TracesDirectory,
        });
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser is not null)
            await _browser.DisposeAsync();

        _playwright?.Dispose();
        if (Directory.Exists(TracesDirectory))
            Directory.Delete(TracesDirectory, recursive: true);
    }
}
