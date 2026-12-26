using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Invariants;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A test class's page on the shared test host with the made-up live messenger, which the first such page
/// starts.</summary>
public abstract class OnSyntheticHostPage(SyntheticHost host) : IAppPage, IAsyncLifetime
{
    private BrowserPage? _page;

    public AppHost Host => Started.Host;

    public IBrowserContext Context => Started.Context;

    public IPage Page => Started.Page;

    public PageWatch Watch => Started.Watch;

    private BrowserPage Started => _page ?? throw new InvalidOperationException(E2ESwitch.SkipReason);

    /// <summary>The page on the host once it answers.</summary>
    protected abstract BrowserPage PageOn(AppHost started);

    public async ValueTask InitializeAsync()
    {
        if (!E2ESwitch.IsOn)
            return;

        _page = PageOn(await host.StartedAsync());
        await _page.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        if (_page is not null)
            await _page.DisposeAsync();
    }
}
