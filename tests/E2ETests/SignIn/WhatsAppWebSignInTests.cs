using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.TestData.Exports;
using MultiMessengerAnalytics.TestData.Scenario;
using MultiMessengerAnalytics.TestData.Worlds;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.SignIn;

/// <summary>On a host of its own: a session of WhatsApp Web's files alone joins whichever WhatsApp session the host
/// already holds.</summary>
public class WhatsAppWebSignInTests(OwnHostPage app) : E2ETest(app), IClassFixture<OwnHostPage>
{
    [E2EFact]
    public async Task ASessionOfWebFilesAlone_NamesItsOwnerYou()
    {
        // Arrange
        var world = TinyWorld.Create(new Person(7105, "Lane", "Hollis"));
        var chat = world.Chats.Single(chat => chat.Kind == ChatKind.Private);

        // Act
        await SignInPage.WithExportAsync(Page, ExportSignIn.WhatsApp(world, [(chat, WhatsAppDevice.Web)]), FirstRunChoices.Default);

        // Assert
        await Expect(AppShell.HomeGreeting(Page)).ToHaveTextAsync("You");
    }
}
