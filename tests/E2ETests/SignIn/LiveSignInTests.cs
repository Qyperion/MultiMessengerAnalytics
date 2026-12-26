using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.TestData.Generation;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.SignIn;

/// <summary>The live sign-in of the made-up messenger on the shared test host.</summary>
public class LiveSignInTests(SyntheticHostPage app) : E2ETest(app), IClassFixture<SyntheticHostPage>
{
    private static readonly (string List, string Conversation)[] ConversationOfEachKind =
    [
        ("Private chats", WorldGenerator.DailyPartner.FullName),
        ("Bots", WorldGenerator.Bot.FullName),
        ("Groups", WorldGenerator.SmallGroupName),
        ("Channels", WorldGenerator.UnsignedChannelName),
    ];

    [E2EFact]
    public async Task ThePhoneNumberItsCodeAndThePassword_SignIn_AndTheListsShowConversationsOfEveryKind()
    {
        // Arrange
        var account = SyntheticScenarios.Guarded;

        // Act
        await SignInPage.WithPhoneAsync(Page, PhoneSignIn.Of(account), FirstRunChoices.Default);

        // Assert
        await Expect(AppShell.HomeGreeting(Page)).ToHaveTextAsync(account.Owner.FullName);
        foreach (var (list, conversation) in ConversationOfEachKind)
        {
            await AppShell.MenuItem(Page, list).ClickAsync();
            await Expect(ConversationList.Row(Page, conversation)).ToBeVisibleAsync();
        }
    }
}
