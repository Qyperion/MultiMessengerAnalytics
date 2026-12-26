using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;

using System.Text.RegularExpressions;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Walk;

/// <summary>The pages around the statistics: home, the lists, settings, glossary, about, cache, diagnostics, the
/// page for an unknown address and the chat finder.</summary>
public partial class PagesWalkTests(SessionPage<SmallWorldSession> app) : E2ETest(app), IClassFixture<SessionPage<SmallWorldSession>>
{
    public const string UnknownAddress = "/no-such-page";

    [E2ETheory]
    [InlineData("/")]
    [InlineData("/dashboard")]
    [InlineData("/dialogs")]
    [InlineData("/bots")]
    [InlineData("/groups")]
    [InlineData("/channels")]
    [InlineData("/about")]
    [InlineData("/diagnostics/telegram")]
    [InlineData("/diagnostics/workflows")]
    public async Task APage_HoldsTheInvariants(string route)
    {
        // Arrange
        var check = new PageCheck(App, $"page:{route}");

        // Act
        await check.RunAsync(
            async () =>
            {
                await BlazorCircuit.OpenAsync(Page, route);
                await check.CheckAsync(route);
            },
            () => route);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task AnUnknownAddress_ShowsThePageNotFound()
    {
        // Arrange
        var check = new PageCheck(App, "not found");

        // Act
        await check.RunAsync(
            async () =>
            {
                await BlazorCircuit.OpenAsync(Page, UnknownAddress);
                await Expect(Page.Locator(".not-found .ant-result-title")).ToBeVisibleAsync();
                await check.CheckAsync(UnknownAddress);
            },
            () => UnknownAddress);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task TheGlossary_HoldsTheInvariants_InEveryScope()
    {
        // Arrange
        var check = new PageCheck(App, "glossary");
        const string Where = "Glossary";

        // Act
        await check.RunAsync(
            async () =>
            {
                await BlazorCircuit.OpenAsync(Page, "/glossary");
                await check.CheckAsync(Where);
                await InTabSwitches.EveryPositionAsync(Page, check, Where);
            },
            () => Where);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task CacheManagement_HoldsTheInvariants_OnEveryTab()
    {
        // Arrange
        var check = new PageCheck(App, "cache management");
        var walk = new TabWalk(Page, check);

        // Act
        await check.RunAsync(
            async () =>
            {
                await BlazorCircuit.OpenAsync(Page, "/cache-management");
                await walk.EveryTabAsync("Cache management", withSwitches: false);
            },
            () => walk.Where);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task Settings_ShowsEverySection_AndASwitchTurnsAndTurnsBack()
    {
        // Arrange
        var check = new PageCheck(App, "settings");
        var where = "Settings";
        var sections = Page.Locator("section.settings-section");
        var extras = Page.Locator(".setting-row").Filter(new LocatorFilterOptions { HasText = "Loading page extras" }).Locator(".ant-switch");

        // Act
        await check.RunAsync(
            async () =>
            {
                await BlazorCircuit.OpenAsync(Page, "/settings");
                await Expect(sections.First).ToBeVisibleAsync();
                foreach (var section in await sections.AllAsync())
                    await Expect(section).ToBeVisibleAsync();
                await check.CheckAsync(where);

                var wasOn = await extras.EvaluateAsync<bool>("toggle => toggle.classList.contains('ant-switch-checked')");
                await extras.ClickAsync();
                await ExpectSwitchAsync(extras, on: !wasOn);
                await check.CheckAsync(where = "Settings › Loading page extras turned");
                await extras.ClickAsync();
                await ExpectSwitchAsync(extras, on: wasOn);
                await check.CheckAsync(where = "Settings › Loading page extras turned back");
            },
            () => where);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task ASavedSetting_OutlivesAVisitToAbout_AndTheNextSave()
    {
        // Arrange
        await SettingsPage.SetSwitchAsync(Page, SettingsPage.LoadingExtras, on: true);

        // Act
        await Page.Locator(".app-footer__links a").Filter(new LocatorFilterOptions { HasText = "Privacy & your data" }).ClickAsync();
        await Page.Locator("a.about-back").ClickAsync();
        await AppShell.MenuItem(Page, "Settings").ClickAsync();

        // Assert
        await SettingsPage.ExpectSwitchAsync(Page, SettingsPage.LoadingExtras, on: true);
        await SettingsPage.TurnAsync(Page, SettingsPage.DebugTab, on: true);
        await BlazorCircuit.OpenAsync(Page, SettingsPage.Route);
        await SettingsPage.ExpectSwitchAsync(Page, SettingsPage.LoadingExtras, on: true);
        await SettingsPage.ExpectSwitchAsync(Page, SettingsPage.DebugTab, on: true);

        await SettingsPage.TurnAsync(Page, SettingsPage.LoadingExtras, on: false);
        await SettingsPage.TurnAsync(Page, SettingsPage.DebugTab, on: false);
    }

    [E2EFact]
    public async Task TheChatFinder_OpensOnItsKeys_AndOpensTheChatItFinds()
    {
        // Arrange
        var check = new PageCheck(App, "chat finder");
        var chat = WalkSubjects.ChatOf(WalkSubjects.SmallWorld, WalkSubjects.RichChat);
        var where = "Home › Ctrl+K";
        var finder = Page.Locator("input.chat-finder__input");

        // Act
        await check.RunAsync(
            async () =>
            {
                await BlazorCircuit.OpenAsync(Page, "/dashboard");
                await Expect(finder).ToBeEnabledAsync();
                await AppShell.OpenChatFinderAsync(Page);
                await Page.Keyboard.TypeAsync(chat.Name[..4]);
                await Expect(Page.Locator(".chat-finder__panel")).ToContainTextAsync(chat.Name);
                await check.CheckAsync(where = $"Home › Ctrl+K › “{chat.Name[..4]}”");

                await Page.Locator(".chat-finder__panel .chat-finder__name").Filter(new LocatorFilterOptions { HasText = chat.Name }).ClickAsync();
                await Page.WaitForURLAsync(url => new Uri(url).AbsolutePath == WalkSubjects.StatisticsRoute(chat));
                await StatTree.WaitUntilShownAsync(Page);
                await check.CheckAsync(where = $"{chat.Name} from the chat finder");
            },
            () => where);

        // Assert
        check.AssertClean();
    }

    private static Task ExpectSwitchAsync(ILocator toggle, bool on) => on
        ? Expect(toggle).ToHaveClassAsync(SwitchOn())
        : Expect(toggle).Not.ToHaveClassAsync(SwitchOn());

    [GeneratedRegex(@"\bant-switch-checked\b", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SwitchOn();
}
