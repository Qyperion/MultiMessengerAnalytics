using Microsoft.Playwright;

using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.TestData.Generation;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Live;

/// <summary>Accounts kept side by side, signed out of, returned to and cleared, on a host of its own that a test may
/// restart.</summary>
public class LiveAccountTests(OwnSyntheticHostPage app) : E2ETest(app), IClassFixture<OwnSyntheticHostPage>
{
    private static readonly string Messenger = SyntheticConversationProviderInfo.MessengerDisplayName;

    private ILocator CheckedView => Page.Locator(".view-mode-switch .ant-radio-button-wrapper-checked");

    [E2EFact]
    public async Task TwoAccounts_SwitchedFromTheAccountMenu_EachKeepItsOwnChatsAndView()
    {
        // Arrange
        var first = SyntheticScenarios.Normal;
        var second = SyntheticScenarios.GrowsOnRefresh;
        await LiveSignIn.AsAsync(App, first);
        await BlazorCircuit.OpenAsync(Page, "/dialogs");
        await ViewMode.ChooseAsync(Page, simple: true);
        await AppShell.AccountMenuAsync(Page, "Sign in with another account");
        await Page.WaitForURLAsync(url => new Uri(url).AbsolutePath == SignInPage.Route);
        await BlazorCircuit.WaitUntilInteractiveAsync(Page);
        await SignInPage.BackLink(Page, "Back").ClickAsync();
        await Expect(SignInPage.SavedAccounts(Page, first.Owner.FullName)).ToBeVisibleAsync();
        await SignInPage.ChoosePhoneStepAsync(Page, Messenger);
        await SignInPage.FinishPhoneSignInAsync(Page, PhoneSignIn.Of(second), FirstRunChoices.Default);
        LiveSignIn.Noted(App, second);
        await BlazorCircuit.OpenAsync(Page, "/dialogs");
        var worldChats = await LiveChats.PrivateChatsAsync(Page);
        await ConversationList.RefreshAsync(Page);
        await Expect(LiveChats.PrivateChatsCount(Page)).ToContainTextAsync($"{worldChats + 1} private chats");

        // Act
        await SwitchToAsync(first);
        await BlazorCircuit.OpenAsync(Page, "/dialogs");

        // Assert
        await Expect(LiveChats.PrivateChatsCount(Page)).ToContainTextAsync($"{worldChats} private chats");
        await Expect(CheckedView).ToHaveTextAsync("Simple");
        await SwitchToAsync(second);
        await BlazorCircuit.OpenAsync(Page, "/dialogs");
        Assert.True(await LiveChats.PrivateChatsAsync(Page) > worldChats, "The second account lost the chat its refresh brought.");
        await Expect(CheckedView).ToHaveTextAsync("Full");
    }

    [E2EFact]
    public async Task ContinuingAfterLoggingOut_ReturnsWithoutACode_AlsoAfterTheHostRestarts()
    {
        // Arrange
        var account = SyntheticScenarios.Normal;
        await LiveSignIn.AsAsync(App, account);

        // Act
        await AppShell.SignOutAsync(Page);
        await ContinueAsAsync(account);
        await AppShell.SignOutAsync(Page);
        await RestartHostAsync();
        await BlazorCircuit.OpenAsync(Page, SignInPage.Route);
        await ContinueAsAsync(account);

        // Assert
        await Expect(AppShell.HomeGreeting(Page)).ToHaveTextAsync(account.Owner.FullName);
    }

    [E2EFact]
    public async Task ClearingAnAccountsData_TakesItOffTheSignInPage()
    {
        // Arrange
        var account = SyntheticScenarios.Throttled;
        await LiveSignIn.AsAsync(App, account);
        await AppShell.SignOutAsync(Page);
        LiveSignIn.SignedOut(App);
        var row = Page.Locator(".saved-account").Filter(new LocatorFilterOptions
        {
            Has = Page.Locator(".saved-account__name", new PageLocatorOptions { HasText = account.Owner.FullName }),
        });
        await Expect(row).ToBeVisibleAsync();

        // Act
        await row.Locator("button:has(.anticon-delete)").ClickAsync();
        await Page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Clear data" }).ClickAsync();

        // Assert
        await Expect(row).ToHaveCountAsync(0);
    }

    [E2EFact]
    public async Task AChatListThatFailsToLoad_SaysWhy_AndTryAgainLoadsIt()
    {
        // Arrange
        var account = SyntheticScenarios.ListFailsFirst;
        await LiveSignIn.AsAsync(App, account);
        // Nothing kept and a new provider after the restart: the list the page asks for is the messenger's first read.
        await SettingsPage.SetSwitchAsync(Page, SettingsPage.KeepDownloadedData, on: false);
        await RestartHostAsync();
        try
        {
            // Act
            await ResumeAsync(account);
            await Expect(LoadFailure.ListAlert(Page)).ToContainTextAsync("Your chat list could not be loaded");
            await Expect(LoadFailure.ListAlert(Page)).ToContainTextAsync($"{Messenger} asked to wait 10 min before continuing");
            await LoadFailure.ListTryAgain(Page).ClickAsync();

            // Assert
            await Expect(LoadFailure.ListAlert(Page)).ToBeHiddenAsync();
            await AppShell.MenuItem(Page, "Private chats").ClickAsync();
            await Expect(ConversationList.Row(Page, WorldGenerator.DailyPartner.FullName)).ToBeVisibleAsync();
        }
        finally
        {
            await SettingsPage.SetSwitchAsync(Page, SettingsPage.KeepDownloadedData, on: true);
        }
    }

    // Left open, the page would reload itself as soon as the host is back, over the navigation of the test.
    private async Task RestartHostAsync()
    {
        await Page.GotoAsync("about:blank");
        await Host.RestartAsync();
    }

    private async Task SwitchToAsync(SyntheticScenario account)
    {
        await AppShell.AccountMenuAsync(Page, account.Owner.FullName);
        await Page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/dashboard");
        await BlazorCircuit.WaitUntilInteractiveAsync(Page);
        LiveSignIn.Noted(App, account);
    }

    /// <summary>From the sign-in page open now, back to the account by its row, which asks for no code.</summary>
    private async Task ContinueAsAsync(SyntheticScenario account)
    {
        await SignInPage.SavedAccounts(Page, account.Owner.FullName).ClickAsync();
        await Page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/dashboard");
        await BlazorCircuit.WaitUntilInteractiveAsync(Page);
        await Expect(AppShell.HomeGreeting(Page)).ToHaveTextAsync(account.Owner.FullName);
        LiveSignIn.Noted(App, account);
    }

    /// <summary>Opens the home page after a restart: the page is still signed in, or it goes back by the account's row.</summary>
    private async Task ResumeAsync(SyntheticScenario account)
    {
        await BlazorCircuit.OpenAsync(Page, "/");
        var row = SignInPage.SavedAccounts(Page, account.Owner.FullName);
        await Expect(AppShell.HomeGreeting(Page).Or(row)).ToBeVisibleAsync();
        if (await row.IsVisibleAsync())
            await ContinueAsAsync(account);
    }
}
