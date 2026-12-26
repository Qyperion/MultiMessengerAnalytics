using Microsoft.Playwright;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>A page loaded from the address comes prerendered first: it looks whole, but nothing on it answers a click
/// until its circuit starts, and a click made before that is lost.</summary>
public static class BlazorCircuit
{
    // Blazor marks a prerendered root with "bl-root" comments and drops them once the circuit renders the root itself,
    // whose own boundaries are "!" comments.
    private const string IsInteractiveScript = """
        () => {
            const comments = document.createTreeWalker(document, NodeFilter.SHOW_COMMENT);
            let rendered = false;
            while (comments.nextNode()) {
                const text = comments.currentNode.nodeValue;
                if (text.startsWith('bl-root') || text.startsWith('/bl-root')) return false;
                if (text === '!') rendered = true;
            }
            return rendered;
        }
        """;

    /// <summary>Opens <paramref name="route"/> and waits until the page answers.</summary>
    public static async Task OpenAsync(IPage page, string route)
    {
        ArgumentNullException.ThrowIfNull(page);

        await page.GotoAsync(route);
        await WaitUntilInteractiveAsync(page);
    }

    public static Task WaitUntilInteractiveAsync(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);

        return page.WaitForFunctionAsync(IsInteractiveScript);
    }
}
