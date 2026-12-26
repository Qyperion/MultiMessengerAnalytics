using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Live;

/// <summary>The invariants read from a page and its browser, each shown to fire on a violation the test makes itself: one
/// that catches nothing would pass every walk. The host's errors have theirs in <see cref="LiveFailureTests"/>; an address or
/// a tab that misleads is recorded by the walk that meets it.</summary>
public class InvariantControlTests(SyntheticSessionPage<LiveSession> app) : E2ETest(app), IClassFixture<SyntheticSessionPage<LiveSession>>
{
    private const string Before = "the page as it came";
    private const string After = "the page after the violation";

    [E2EFact]
    public async Task AnErrorInTheConsole_IsAConsoleViolation()
    {
        // Act
        var check = await CheckAroundAsync("control:console", () => Page.EvaluateAsync("() => console.error('An error the test wrote')"));

        // Assert
        AssertCaught(check, Invariant.Console, "An error the test wrote");
    }

    [E2ETheory]
    [InlineData(Invariant.Charts, "could not be drawn", "<div class='safe-echart__failed'>This chart could not be drawn.</div>")]
    [InlineData(Invariant.Text, "Average NaN messages", "<p>Average NaN messages</p>")]
    [InlineData(Invariant.Content, "holds nothing", "<div class='ant-card'><div class='ant-card-body'></div></div>")]
    [InlineData(Invariant.Layout, "px wide", "<div style='width: 3000px'>Wider than the window</div>")]
    [InlineData(Invariant.Circuit, "lost the server", "<div id='components-reconnect-modal'>Rejoining the server</div>")]
    public async Task MarkupThatBreaksAnInvariant_IsAViolationOfIt(string invariant, string detail, string markup)
    {
        // Act
        var check = await CheckAroundAsync($"control:{invariant}", () => Page.EvaluateAsync(
            "markup => document.querySelector('.ant-layout-content').insertAdjacentHTML('afterbegin', markup)", markup));

        // Assert
        AssertCaught(check, invariant, detail);
    }

    [E2EFact]
    public async Task ARequestForAnAddressTheAppDoesNotHave_IsANetworkViolation()
    {
        // Act
        var check = await CheckAroundAsync("control:network", () => Page.EvaluateAsync("() => fetch('/no-such-resource.json')"));

        // Assert
        AssertCaught(check, Invariant.Network, "404 GET");
    }

    private async Task<PageCheck> CheckAroundAsync(string scope, Func<Task> violate)
    {
        await BlazorCircuit.OpenAsync(Page, "/");
        var check = new PageCheck(App, scope);
        await check.CheckAsync(Before);
        await violate();
        await check.CheckAsync(After);
        return check;
    }

    private static void AssertCaught(PageCheck check, string invariant, string detail)
    {
        Assert.DoesNotContain(check.Found, violation => violation.Where == Before);
        Assert.Contains(check.Found, violation =>
            violation.Invariant == invariant && violation.Where == After && violation.Detail.Contains(detail, StringComparison.Ordinal));
    }
}
