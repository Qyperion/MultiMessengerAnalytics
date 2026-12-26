using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Driver;

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>An account of a file provider, signed in with its export.</summary>
public abstract class ExportSession : SignedInSession
{
    protected abstract ExportSignIn SignIn { get; }

    protected sealed override Task SignInAsync(IPage page) => SignInPage.WithExportAsync(page, SignIn, FirstRunChoices.Default);
}
