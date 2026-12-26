using Microsoft.Playwright;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>A browser test: the class shares one page, and a test that fails leaves its trace and its page under
/// <see cref="E2EPaths.Artifacts"/>.</summary>
public abstract class E2ETest(IAppPage app) : IAsyncLifetime
{
    protected IPage Page => app.Page;

    protected IBrowserContext Context => app.Context;

    protected AppHost Host => app.Host;

    protected IAppPage App => app;

    public async ValueTask InitializeAsync()
    {
        if (!E2ESwitch.IsOn)
            return;

        await Context.Tracing.StartChunkAsync(new TracingStartChunkOptions { Title = TestName });
    }

    public async ValueTask DisposeAsync()
    {
        if (!E2ESwitch.IsOn)
            return;

        if (TestContext.Current.TestState?.Result != TestResult.Failed)
        {
            await Context.Tracing.StopChunkAsync();
            return;
        }

        var folder = E2EPaths.ArtifactsOf(TestName);
        Directory.CreateDirectory(folder);
        await Context.Tracing.StopChunkAsync(new TracingStopChunkOptions { Path = Path.Combine(folder, "trace.zip") });
        await Page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(folder, "page.png"), FullPage = true });
    }

    private static string TestName =>
        $"{TestContext.Current.TestClass?.TestClassSimpleName}.{TestContext.Current.TestMethod?.MethodName}{Row}";

    // The rows of a theory fail apart, and each keeps its own trace.
    private static string Row => TestContext.Current.Test?.TestDisplayName is { } name && name.Contains('(', StringComparison.Ordinal)
        ? name[name.IndexOf('(', StringComparison.Ordinal)..]
        : string.Empty;
}
