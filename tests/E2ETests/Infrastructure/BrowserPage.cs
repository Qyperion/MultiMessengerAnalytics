using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Invariants;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A test class's own browser context and page on the host, traced from the start: each test records its
/// part of the trace (<see cref="E2ETest"/>). Every document of it carries <see cref="InPageScript"/>.</summary>
public abstract class BrowserPage(AppHost host, AppBrowser browser) : IAppPage, IAsyncLifetime
{
    public const string Locale = "en-US";
    public const string TimeZone = "Europe/Kyiv";

    private IBrowserContext? _context;
    private IPage? _page;
    private PageWatch? _watch;

    public AppHost Host => host;

    public IBrowserContext Context => _context ?? throw new InvalidOperationException(E2ESwitch.SkipReason);

    public IPage Page => _page ?? throw new InvalidOperationException(E2ESwitch.SkipReason);

    public PageWatch Watch => _watch ?? throw new InvalidOperationException(E2ESwitch.SkipReason);

    /// <summary>The cookies and storage the context starts with; none for a context that signs in itself.</summary>
    protected virtual Task<string?> StorageStateAsync(AppHost host, AppBrowser browser) => Task.FromResult<string?>(null);

    public static async Task<IBrowserContext> NewContextAsync(AppHost host, AppBrowser browser, string? storageState)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(browser);

        var context = await browser.Browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = host.Address.ToString(),
            ViewportSize = new ViewportSize { Width = 1920, Height = 1080 },
            Locale = Locale,
            TimezoneId = TimeZone,
            // The app asks the browser and then draws its charts without animation.
            ReducedMotion = ReducedMotion.Reduce,
            StorageState = storageState,
        });
        await context.AddInitScriptAsync(InPageScript.Script);
        return context;
    }

    public async ValueTask InitializeAsync()
    {
        if (!E2ESwitch.IsOn)
            return;

        _context = await NewContextAsync(host, browser, await StorageStateAsync(host, browser));
        await _context.Tracing.StartAsync(new TracingStartOptions { Screenshots = true, Snapshots = true });
        _page = await _context.NewPageAsync();
        _watch = new PageWatch(_page);
    }

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        if (_context is null)
            return;

        await _context.Tracing.StopAsync();
        await _context.DisposeAsync();
    }
}
