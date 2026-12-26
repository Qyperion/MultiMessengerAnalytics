using Microsoft.Playwright;

using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.TestData.Scenario;
using MultiMessengerAnalytics.TestData.Worlds;

using System.Globalization;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.SignIn;

public class TelegramExportSignInTests(AppPage app) : E2ETest(app), IClassFixture<AppPage>
{
    private static ExportSignIn TinyExport() => ExportSignIn.Telegram(TinyWorld.Create());

    private static string Count(int count) => count.ToString(CultureInfo.GetCultureInfo(BrowserPage.Locale));

    [E2EFact]
    public async Task ATinyExport_ListsBothChats_AndThePrivateChatsOverviewCountsItsMessages()
    {
        // Arrange
        await Context.ClearCookiesAsync();
        await SignInPage.WithExportAsync(Page, TinyExport(), FirstRunChoices.Default);
        var partner = ConversationList.Row(Page, TinyWorld.Partner.FullName);

        // Act
        await AppShell.MenuItem(Page, "Groups").ClickAsync();
        var groupMessages = ConversationList.Cell(ConversationList.Row(Page, TinyWorld.GroupName), "Messages");
        await Expect(groupMessages).ToHaveTextAsync(Count(TinyWorld.GroupMessages));

        await AppShell.MenuItem(Page, "Private chats").ClickAsync();
        await Expect(ConversationList.Cell(partner, "Messages")).ToHaveTextAsync(Count(TinyWorld.PrivateChatMessages));
        await ConversationList.OpenAsync(Page, partner);

        // Assert
        await Expect(StatisticsPage.Kpi(Page, "Messages")).ToHaveTextAsync(Count(TinyWorld.PrivateChatMessages));
    }

    [E2EFact]
    public async Task ASecondSignInWithTheSameExport_KeepsOneAccountOnTheSignInPage()
    {
        // Arrange
        await Context.ClearCookiesAsync();
        await SignInPage.WithExportAsync(Page, TinyExport(), FirstRunChoices.Default);
        await Context.ClearCookiesAsync();

        // Act
        await SignInPage.WithExportAsync(Page, TinyExport(), FirstRunChoices.Default);
        await Context.ClearCookiesAsync();
        await BlazorCircuit.OpenAsync(Page, SignInPage.Route);

        // Assert
        await Expect(SignInPage.SavedAccounts(Page, TinyWorld.Owner.FullName)).ToHaveCountAsync(1);
    }

    [E2EFact]
    public async Task UpdatingFromANewExport_ReviewsTheChatItAdds_AndOnceAppliedListsIt()
    {
        // Arrange
        var owner = new Person(7109, "Harper", "Lane");
        var earlier = TinyWorld.Create(owner);
        var added = EdgeCases.ChatOf("One message", owner);
        var newer = earlier with { Chats = [.. earlier.Chats, added] };
        var review = Page.GetByText("What the new export changes", new PageGetByTextOptions { Exact = true });
        await Context.ClearCookiesAsync();
        await SignInPage.WithExportAsync(Page, ExportSignIn.Telegram(earlier), FirstRunChoices.Default);

        // Act
        await AppShell.AccountMenuAsync(Page, "Update from a new export");
        await SignInPage.ChooseFilesAsync(Page, ExportSignIn.Telegram(newer).Files);
        await Expect(review).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = SignInPage.ImportTimeoutMilliseconds });
        await Expect(SignInPage.SummaryFact(Page, "Added")).ToContainTextAsync($"“{added.Name}”");
        // Applying loads the page anew, which drops the mark.
        await Page.EvaluateAsync("() => { window.__beforeApply = true; }");
        await Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Apply", Exact = true }).ClickAsync();
        await Page.WaitForFunctionAsync("() => window.__beforeApply === undefined");
        await BlazorCircuit.WaitUntilInteractiveAsync(Page);
        await AppShell.MenuItem(Page, "Private chats").ClickAsync();

        // Assert
        await Expect(ConversationList.Row(Page, added.Name)).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task LoggingOut_KeepsTheAccountOnTheSignInPage_AndContinuingReturnsToIt()
    {
        // Arrange
        await Context.ClearCookiesAsync();
        await SignInPage.WithExportAsync(Page, TinyExport(), FirstRunChoices.Default);

        // Act
        await AppShell.SignOutAsync(Page);
        var account = SignInPage.SavedAccounts(Page, TinyWorld.Owner.FullName);
        await Expect(account).ToHaveCountAsync(1);
        await account.ClickAsync();

        // Assert
        await Expect(AppShell.HomeGreeting(Page)).ToBeVisibleAsync();
    }
}
