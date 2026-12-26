using Microsoft.AspNetCore.Components;
using Microsoft.Playwright;

using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;

using System.Reflection;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Walk;

/// <summary>The demo: everyone is signed in, no page leads to one it has closed, and whatever a visitor does, its data
/// folder keeps every row as it was prepared.</summary>
public class DemoWalkTests(DemoHostPage app) : E2ETest(app), IClassFixture<DemoHostPage>
{
    private static readonly string[] Closed =
        [.. DemoPages.Closed.SelectMany(page => page.GetCustomAttributes<RouteAttribute>()).Select(route => route.Template)];

    public static TheoryData<string> ClosedRoutes => [.. Closed];

    public static TheoryData<string> Chats => [WalkSubjects.RichChat, WalkSubjects.LargeGroup, WalkSubjects.SignedChannel];

    private ILocator Strip => Page.Locator(".demo-strip");

    [E2EFact]
    public async Task TheFirstAddress_OpensHome_WithoutASignIn_ToTwoVisitorsAtOnce()
    {
        // Arrange
        await using var otherContext = await Context.Browser!.NewContextAsync(new BrowserNewContextOptions { BaseURL = Host.Address.ToString() });
        await otherContext.AddInitScriptAsync(InPageScript.Script);
        var other = await otherContext.NewPageAsync();

        // Act
        await Task.WhenAll(Page.GotoAsync("/"), other.GotoAsync("/"));

        // Assert
        foreach (var visitor in new[] { Page, other })
        {
            await Expect(AppShell.HomeGreeting(visitor)).ToBeVisibleAsync();
            Assert.Equal("/dashboard", new Uri(visitor.Url).AbsolutePath);
        }

        var chat = WalkSubjects.ChatOf(WalkSubjects.SmallWorld, WalkSubjects.RichChat);
        await Task.WhenAll(
            BlazorCircuit.OpenAsync(Page, WalkSubjects.StatisticsRoute(chat)),
            BlazorCircuit.OpenAsync(other, $"{GlobalRun.Statistics}?scope=private"));
        await StatTree.WaitUntilShownAsync(Page);
        await StatTree.WaitUntilShownAsync(other);
        AssertNothingStored();
    }

    [E2ETheory]
    [InlineData("/dashboard")]
    [InlineData("/dialogs")]
    [InlineData("/bots")]
    [InlineData("/groups")]
    [InlineData("/channels")]
    [InlineData("/glossary")]
    [InlineData("/about")]
    [InlineData(PagesWalkTests.UnknownAddress, "not found")]
    public async Task APage_HoldsTheInvariants_AndSaysThatItIsADemo(string route, string? scope = null)
    {
        // Arrange
        var check = new PageCheck(App, scope ?? $"demo:{route}", closedRoutes: Closed);

        // Act
        await check.RunAsync(
            async () =>
            {
                await BlazorCircuit.OpenAsync(Page, route);
                await Expect(Strip).ToBeVisibleAsync();
                await check.CheckAsync(route);
            },
            () => route);

        // Assert
        check.AssertClean();
        AssertNothingStored();
    }

    [E2ETheory]
    [MemberData(nameof(Chats))]
    public async Task EveryTab_OfAChat_HoldsTheInvariants(string subject)
    {
        // Arrange
        var chat = WalkSubjects.ChatOf(WalkSubjects.SmallWorld, subject);
        var check = new PageCheck(App, $"demo:{subject}", WalkSubjects.Messenger, Closed);
        var walk = new TabWalk(Page, check);

        // Act
        await check.RunAsync(
            async () =>
            {
                await BlazorCircuit.OpenAsync(Page, WalkSubjects.StatisticsRoute(chat));
                await walk.EveryTabAsync(subject, withSwitches: false);
                await Expect(Strip).ToBeAttachedAsync();
            },
            () => walk.Where);

        // Assert
        check.AssertClean();
        AssertNothingStored();
    }

    [E2ETheory]
    [InlineData("private")]
    [InlineData("groups")]
    public async Task EveryTab_OfGlobal_HoldsTheInvariants_AndTheChatsAreNotForManaging(string scope)
    {
        // Arrange
        var check = new PageCheck(App, $"demo:global:{scope}", WalkSubjects.Messenger, Closed);
        var walk = new TabWalk(Page, check);

        // Act
        await check.RunAsync(
            async () =>
            {
                await BlazorCircuit.OpenAsync(Page, $"{GlobalRun.Statistics}?scope={scope}");
                await walk.EveryTabAsync($"Global {scope}", withSwitches: false);
                await Expect(Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Manage chats" })).ToHaveCountAsync(0);
                await Expect(Page.Locator(".global-stats-freshness")).ToHaveCountAsync(0);
            },
            () => walk.Where);

        // Assert
        check.AssertClean();
        AssertNothingStored();
    }

    [E2EFact]
    public async Task Wrapped_HoldsTheInvariants_AndCarriesNoStrip()
    {
        // Arrange
        var check = new PageCheck(App, "demo:wrapped", closedRoutes: Closed);
        var walk = new WrappedWalk(Page, check);

        // Act
        await check.RunAsync(
            async () =>
            {
                await walk.EverySlideOfEveryYearAsync(WalkSubjects.ChatOf(WalkSubjects.SmallWorld, WalkSubjects.RichChat));
                await Expect(Strip).ToHaveCountAsync(0);
            },
            () => walk.Where);

        // Assert
        check.AssertClean();
        AssertNothingStored();
    }

    [E2ETheory]
    [MemberData(nameof(ClosedRoutes))]
    public async Task AClosedPage_LeadsHome_ByItsAddressAndFromAnotherPage(string route)
    {
        // Act & Assert: the address itself
        await Page.GotoAsync(route);
        await ExpectHomeAsync();

        // Act & Assert: the same address inside a running page
        await BlazorCircuit.OpenAsync(Page, "/glossary");
        await Page.EvaluateAsync("route => Blazor.navigateTo(route)", route);
        await ExpectHomeAsync();
        AssertNothingStored();
    }

    [E2EFact]
    public async Task WhatAVisitorChooses_HoldsUntilTheReload_AndIsNotStored()
    {
        // Arrange
        await BlazorCircuit.OpenAsync(Page, WalkSubjects.StatisticsRoute(WalkSubjects.ChatOf(WalkSubjects.SmallWorld, WalkSubjects.RichChat)));
        await StatTree.WaitUntilShownAsync(Page);
        var tabs = (await StatTree.ReadAsync(Page)).Top.Select(tab => tab.Text).ToList();

        // Act
        await Page.Locator(".view-mode-switch .ant-radio-button-wrapper").Filter(new LocatorFilterOptions { HasText = "Simple" }).ClickAsync();
        await Expect(Page.Locator(".view-mode-switch .ant-radio-button-wrapper-checked")).ToHaveTextAsync("Simple");
        // The switch turns before the tabs do.
        await Page.WaitForFunctionAsync("tabs => window.__e2e.tree().top.map(tab => tab.text).join() !== tabs", string.Join(',', tabs));
        await PageCheck.SettleAsync(Page);
        var simpleTabs = (await StatTree.ReadAsync(Page)).Top.Select(tab => tab.Text).ToList();
        await Page.ReloadAsync();
        await BlazorCircuit.WaitUntilInteractiveAsync(Page);
        await StatTree.WaitUntilShownAsync(Page);

        // Assert
        Assert.NotEqual(tabs, simpleTabs);
        Assert.Equal(tabs, (await StatTree.ReadAsync(Page)).Top.Select(tab => tab.Text));
        AssertNothingStored();
    }

    [E2EFact]
    public async Task TheAccount_IsNamed_ButOpensNoMenu()
    {
        // Arrange
        await BlazorCircuit.OpenAsync(Page, "/dashboard");
        await Expect(AppShell.HomeGreeting(Page)).ToBeVisibleAsync();
        var account = Page.Locator(".session-switcher__trigger");

        // Act
        await account.ClickAsync();

        // Assert
        await Expect(account).ToContainTextAsync(WalkSubjects.SmallWorld.Owner.FullName);
        await Expect(Page.Locator(".ant-dropdown")).ToHaveCountAsync(0);
        await Expect(AppShell.MenuItem(Page, "Settings")).ToHaveCountAsync(0);
        await Expect(AppShell.MenuItem(Page, "Glossary")).ToBeVisibleAsync();
        AssertNothingStored();
    }

    private async Task ExpectHomeAsync()
    {
        await Expect(AppShell.HomeGreeting(Page)).ToBeVisibleAsync();
        Assert.Equal("/dashboard", new Uri(Page.Url).AbsolutePath);
    }

    private void AssertNothingStored() => Assert.Empty(app.ChangedRows());
}
