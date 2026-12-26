using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.SignIn;

/// <summary>The live sign-in's mistakes, on a test host of its own: the sign-in logs a code turned down as a warning
/// with its exception, which a walk on the shared test host would take for the host's fault.</summary>
public class LiveSignInMistakeTests(OwnSyntheticHostPage app) : E2ETest(app), IClassFixture<OwnSyntheticHostPage>
{
    [E2EFact]
    public async Task AWrongCode_ShowsTheStepsError_AndTheRightOneAfterIt_SignsIn()
    {
        // Arrange
        var account = SyntheticScenarios.Normal;
        var signIn = PhoneSignIn.Of(account);
        var wrongCode = new string('1', signIn.Code.Length);
        await SignInPage.OpenPhoneStepAsync(Page, signIn.Messenger);
        await SignInPage.EnterPhoneAsync(Page, signIn.Phone);

        // Act
        await SignInPage.EnterCodeAsync(Page, wrongCode);
        await Expect(SignInPage.StepError(Page)).ToHaveTextAsync("Incorrect verification code. Try again.");
        await SignInPage.EnterCodeAsync(Page, signIn.Code);
        await FirstRunDialog.CompleteIfAskedAsync(Page, FirstRunChoices.Default);

        // Assert
        await Expect(AppShell.HomeGreeting(Page)).ToHaveTextAsync(account.Owner.FullName);
    }
}
