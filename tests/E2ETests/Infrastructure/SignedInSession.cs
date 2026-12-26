using Microsoft.Playwright;

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>An account signed in once for the run, by the first class that needs it: its cookies are handed to each
/// class's page (<see cref="SessionPage{TSession}"/>), whichever classes run at the same time. The tests that share it
/// change nothing of the session, or put back what they change.</summary>
public abstract class SignedInSession
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _storageState;

    /// <summary>The signed-in context's cookies and storage, as Playwright writes them.</summary>
    public async Task<string> StorageStateAsync(AppHost host, AppBrowser browser)
    {
        await _gate.WaitAsync();
        try
        {
            if (_storageState is null)
            {
                await using var context = await BrowserPage.NewContextAsync(host, browser, storageState: null);
                var page = await context.NewPageAsync();
                await SignInAsync(page);
                _storageState = await context.StorageStateAsync();
            }

            return _storageState;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Signs a fresh page in, through the first-run dialog where the session is new.</summary>
    protected abstract Task SignInAsync(IPage page);
}
