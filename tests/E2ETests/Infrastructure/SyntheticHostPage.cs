namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A page that starts signed out on the shared test host with the made-up live messenger.</summary>
public sealed class SyntheticHostPage(SyntheticHost host, AppBrowser browser) : OnSyntheticHostPage(host)
{
    protected override BrowserPage PageOn(AppHost started) => new AppPage(started, browser);
}
