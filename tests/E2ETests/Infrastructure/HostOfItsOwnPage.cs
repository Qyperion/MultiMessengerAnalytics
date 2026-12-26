using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Invariants;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A page that starts signed out on a host of its own, over an empty data folder for a sign-in whose outcome
/// depends on the sessions a host already holds, or one that leaves in the host's log what a walk on the shared host
/// would take for the host's fault.</summary>
public abstract class HostOfItsOwnPage(AppHost host, AppBrowser browser) : IAppPage, IAsyncLifetime
{
    private AppPage? _page;

    public AppHost Host => host;

    public IBrowserContext Context => Started.Context;

    public IPage Page => Started.Page;

    public PageWatch Watch => Started.Watch;

    private AppPage Started => _page ?? throw new InvalidOperationException(E2ESwitch.SkipReason);

    public async ValueTask InitializeAsync()
    {
        if (!E2ESwitch.IsOn)
            return;

        await host.InitializeAsync();
        _page = new AppPage(host, browser);
        await _page.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        if (_page is not null)
            await _page.DisposeAsync();

        await host.DisposeAsync();
    }
}
