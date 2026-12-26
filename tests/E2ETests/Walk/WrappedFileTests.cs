using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Walk;

/// <summary>Year Wrapped saved as a file: opened from the disk, with no app behind it, it is the deck of the page.</summary>
public class WrappedFileTests(SessionPage<SmallWorldSession> app) : E2ETest(app), IClassFixture<SessionPage<SmallWorldSession>>
{
    [E2ETheory]
    [MemberData(nameof(WalkSubjects.WithYears), MemberType = typeof(WalkSubjects))]
    public async Task SavedDeck_DrawsEverySlideAsThePageDoes(string chat)
    {
        // Arrange
        await OpenDeckAsync(chat);
        var inApp = await SlidesOfAsync(Page);
        await using var saved = await SaveAsync();

        // Act
        var inFile = await SlidesOfAsync(saved.Page);

        // Assert
        Assert.Equal(inApp, inFile);
        Assert.Empty(await SlidesUnderTheFooterAsync(saved.Page));
        saved.AssertStoodAlone();
    }

    [E2EFact]
    public async Task SavedDeck_TurnsByItsButtonsAndSections_AndReplays()
    {
        // Arrange
        await OpenDeckAsync(WalkSubjects.RichChat);
        await using var saved = await SaveAsync();
        var page = saved.Page;
        var segments = page.Locator(".wrapped-progress-segment");
        var previous = page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Previous slide" });
        var next = page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Next slide" });

        // Act & Assert
        await Expect(previous).ToBeHiddenAsync();
        await next.ClickAsync();
        await ExpectSlideAsync(1);
        await previous.ClickAsync();
        await ExpectSlideAsync(0);
        await page.Locator(".wrapped-nav-zone--next").ClickAsync();
        await ExpectSlideAsync(1);

        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Finale", Exact = true }).ClickAsync();
        await Expect(page.Locator(".wrapped-progress-section.is-current")).ToContainTextAsync("Finale");
        await page.Keyboard.PressAsync("End");
        await ExpectSlideAsync(await segments.CountAsync() - 1);
        await Expect(next).ToBeHiddenAsync();
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Replay" }).ClickAsync();
        await ExpectSlideAsync(0);
        await page.Keyboard.PressAsync("Space");
        await ExpectSlideAsync(1);
        saved.AssertStoodAlone();

        var repository = page.GetByRole(AriaRole.Link);
        await Expect(repository).ToHaveAttributeAsync("href", "https://github.com/Qyperion/MultiMessengerAnalytics");
        await repository.ClickAsync(new LocatorClickOptions { Trial = true });

        async Task ExpectSlideAsync(int index)
        {
            await Expect(page.Locator(".wrapped-progress-segment.is-done")).ToHaveCountAsync(index);
            await Expect(page.Locator(".wrapped-slide")).ToHaveCountAsync(1);
        }
    }

    private async Task OpenDeckAsync(string chat)
    {
        await BlazorCircuit.OpenAsync(Page, WalkSubjects.StatisticsRoute(WalkSubjects.ChatOf(WalkSubjects.SmallWorld, chat)));
        await StatTree.WaitUntilShownAsync(Page);
        await Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "View Year Wrapped" }).ClickAsync();
        await Expect(Page.Locator(".wrapped-slide")).ToBeVisibleAsync();
    }

    private async Task<SavedDeck> SaveAsync()
    {
        var download = await Page.RunAndWaitForDownloadAsync(
            () => Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Save as HTML" }).ClickAsync());
        Assert.EndsWith(".html", download.SuggestedFilename, StringComparison.Ordinal);
        return await SavedDeck.OpenAsync(Context.Browser!, download);
    }

    private static async Task<IReadOnlyList<string>> SlidesUnderTheFooterAsync(IPage page)
    {
        var covered = new List<string>();
        int count = await page.Locator(".wrapped-progress-segment").CountAsync();
        for (int slide = count - 1; slide >= 0; slide--)
        {
            await Expect(page.Locator(".wrapped-progress-segment.is-done")).ToHaveCountAsync(slide);
            if (await page.EvaluateAsync<string?>(SlideUnderTheFooter) is { } kind)
                covered.Add(kind);

            await page.Keyboard.PressAsync("ArrowLeft");
        }

        return covered;
    }

    private const string SlideUnderTheFooter = """
        () => {
            const slide = document.querySelector('.wrapped-slide');
            const footer = document.querySelector('.wrapped-file-footer').getBoundingClientRect();
            const drawn = [...slide.querySelectorAll('.wrapped-frame__text *, .wrapped-frame__visual *, .wrapped-poster, .wrapped-poster__actions')];
            return drawn.some(part => part.getBoundingClientRect().bottom > footer.top) ? slide.className : null;
        }
        """;

    // The kind, the words and the place of every part of each slide, from the first to the last.
    private static async Task<IReadOnlyList<string>> SlidesOfAsync(IPage page)
    {
        var slides = new List<string>();
        int count = await page.Locator(".wrapped-progress-segment").CountAsync();
        await page.Locator(".wrapped-page").PressAsync("Home");
        for (int slide = 0; slide < count; slide++)
        {
            if (slide > 0)
                await page.Locator(".wrapped-page").PressAsync("ArrowRight");

            await Expect(page.Locator(".wrapped-progress-segment.is-done")).ToHaveCountAsync(slide);
            slides.Add(await page.EvaluateAsync<string>(SlideAsDrawn));
        }

        return slides;
    }

    // Without the parts the file leaves out: a slide's links and the poster's ways back into the app.
    private const string SlideAsDrawn = """
        async () => {
            await document.fonts.ready;
            const slide = document.querySelector('.wrapped-slide');
            const parts = [...slide.querySelectorAll('*')].filter(part => !part.closest('.wrapped-frame__links, .wrapped-poster__actions'));
            return slide.className + '\n' + parts.map(part => {
                const box = part.getBoundingClientRect();
                const style = getComputedStyle(part);
                const own = [...part.childNodes].filter(node => node.nodeType === Node.TEXT_NODE).map(node => node.nodeValue).join('').trim();
                return [part.tagName, own, Math.round(box.x), Math.round(box.y), Math.round(box.width), Math.round(box.height),
                    style.color, style.backgroundColor, style.fontSize, style.fontWeight].join(' | ');
            }).join('\n');
        }
        """;

    /// <summary>The file in a browser context of its own, cut off from every network.</summary>
    private sealed class SavedDeck(IBrowserContext context, IPage page, string path) : IAsyncDisposable
    {
        private readonly List<string> _faults = [];

        public IPage Page => page;

        public static async Task<SavedDeck> OpenAsync(IBrowser browser, IDownload download)
        {
            var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.html");
            await download.SaveAsAsync(path);
            var context = await browser.NewContextAsync(new BrowserNewContextOptions
            {
                Offline = true,
                ViewportSize = new ViewportSize { Width = 1920, Height = 1080 },
                // As in the app's own context: a slide stands still from the start.
                ReducedMotion = ReducedMotion.Reduce,
            });
            var saved = new SavedDeck(context, await context.NewPageAsync(), path);
            var address = new Uri(path).AbsoluteUri;
            saved.Page.PageError += (_, error) => saved._faults.Add(error);
            saved.Page.Console += (_, message) =>
            {
                if (message.Type is "error" or "warning")
                    saved._faults.Add(message.Text);
            };
            saved.Page.Request += (_, request) =>
            {
                if (request.Url != address && !request.Url.StartsWith("data:", StringComparison.Ordinal))
                    saved._faults.Add($"asked for {request.Url}");
            };
            await saved.Page.GotoAsync(address);
            return saved;
        }

        public void AssertStoodAlone() => Assert.Empty(_faults);

        public async ValueTask DisposeAsync()
        {
            await context.CloseAsync();
            File.Delete(path);
        }
    }
}
