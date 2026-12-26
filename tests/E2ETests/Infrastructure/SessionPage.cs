namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A page signed in as <typeparamref name="TSession"/>'s account from the start, without a sign-in of its own.</summary>
public sealed class SessionPage<TSession>(AppHost host, AppBrowser browser) : BrowserPage(host, browser)
    where TSession : SignedInSession, new()
{
    private static readonly TSession Session = new();

    protected override async Task<string?> StorageStateAsync(AppHost host, AppBrowser browser) => await Session.StorageStateAsync(host, browser);
}
