using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Invariants;
using MultiMessengerAnalytics.TestData.Scenario;

using System.Text.RegularExpressions;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Walk;

/// <summary>Walks a chat's Year Wrapped slide by slide and holds each to the invariants.</summary>
public sealed partial class WrappedWalk(IPage page, PageCheck check)
{
    public string Where { get; private set; } = "Year Wrapped";

    /// <summary>Opened from its chat: a defect leads an address of its own in a fresh tab to the chat's statistics
    /// instead.</summary>
    public async Task EverySlideOfEveryYearAsync(Chat chat)
    {
        ArgumentNullException.ThrowIfNull(chat);

        Where = $"{chat.Name} › Year Wrapped";
        var segments = page.Locator(".wrapped-progress-segment");
        await BlazorCircuit.OpenAsync(page, WalkSubjects.StatisticsRoute(chat));
        await StatTree.WaitUntilShownAsync(page);
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "View Year Wrapped" }).ClickAsync();
        var years = page.Locator(".wrapped-year-chip");
        await Expect(years.First).ToBeVisibleAsync();
        foreach (var year in await years.AllInnerTextsAsync())
        {
            Where = $"{chat.Name} › Year Wrapped {year}";
            await years.Filter(new LocatorFilterOptions { HasText = year }).ClickAsync();
            await Expect(years.Filter(new LocatorFilterOptions { HasText = year })).ToHaveAttributeAsync("aria-current", "page");
            await Expect(segments.First).ToHaveClassAsync(CurrentSegment());

            var slides = await segments.CountAsync();
            for (var slide = 0; slide < slides; slide++)
            {
                if (slide > 0)
                {
                    await page.Locator(".wrapped-page").PressAsync("ArrowRight");
                    await Expect(segments.Nth(slide)).ToHaveClassAsync(CurrentSegment());
                }

                var kind = await page.Locator(".wrapped-slide").First.GetAttributeAsync("class") ?? string.Empty;
                var name = $"{Where} › slide {slide + 1} of {slides} ({kind.Replace("wrapped-slide", string.Empty, StringComparison.Ordinal).Trim(' ', '-')})";
                await check.CheckAsync(name);
                await AssertEndsAboveItsLinksAsync(name);
                Assert.True(await page.EvaluateAsync<bool>(DaysLieAboveTheZones), $"{name}: a zone that turns the slides covers a day of the calendar and its tooltip");
                Assert.True(await page.EvaluateAsync<bool>(NarrowSidesHoldTheirText), $"{name}: the side of a bar cuts its text when its share is next to nothing");
                if (await page.Locator(".wrapped-night").CountAsync() > 0)
                {
                    await page.EvaluateAsync(MakeEveryNightBusy);
                    await AssertEndsAboveItsLinksAsync($"{name}, every night busy");
                }
            }
        }
    }

    private async Task AssertEndsAboveItsLinksAsync(string name) =>
        Assert.True(await page.EvaluateAsync<bool>(EndsAboveItsLinks), $"{name}: the slide runs under the links at its foot or past the window");

    // As high as an axis gets; the nights of a made-up year are quieter.
    private const string MakeEveryNightBusy = "() => document.querySelectorAll('.wrapped-night .wrapped-dot-axis').forEach(axis => axis.style.height = '400px')";

    // Where a slide has no links, the window's edge stands for them.
    private const string EndsAboveItsLinks = """
        () => {
            const end = document.querySelector('.wrapped-frame__links')?.getBoundingClientRect().top ?? innerHeight;
            return [...document.querySelectorAll('.wrapped-frame__text *, .wrapped-frame__visual *')].every(part => part.getBoundingClientRect().bottom <= end);
        }
        """;

    private const string DaysLieAboveTheZones = """
        () => [...document.querySelectorAll('.wrapped-calendar__day:has(title)')].every(day => {
            const box = day.getBoundingClientRect();
            return document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2) === day;
        })
        """;

    // The two of a made-up year share it more evenly.
    private const string NarrowSidesHoldTheirText = """
        () => [...document.querySelectorAll('.wrapped-split__side, .wrapped-duel__bar')].every(side => {
            const width = side.style.width;
            side.style.width = '0%';
            const text = document.createRange();
            text.selectNodeContents(side);
            const [words, box] = [text.getBoundingClientRect(), side.getBoundingClientRect()];
            side.style.width = width;
            return words.left >= box.left && words.right <= box.right;
        })
        """;

    [GeneratedRegex(@"\bis-current\b", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex CurrentSegment();
}
