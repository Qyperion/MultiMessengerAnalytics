namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A page on the shared test host with the made-up live messenger, signed in as
/// <typeparamref name="TSession"/>'s account from the start.</summary>
public sealed class SyntheticSessionPage<TSession>(SyntheticHost host, AppBrowser browser) : OnSyntheticHostPage(host)
    where TSession : PhoneSession, new()
{
    protected override BrowserPage PageOn(AppHost started) => new SessionPage<TSession>(started, browser);
}
