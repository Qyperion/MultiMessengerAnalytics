using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Invariants;

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A test class's browser context and page on the host.</summary>
public interface IAppPage
{
    AppHost Host { get; }

    IBrowserContext Context { get; }

    IPage Page { get; }

    /// <summary>What the browser has reported about <see cref="Page"/>.</summary>
    PageWatch Watch { get; }
}
