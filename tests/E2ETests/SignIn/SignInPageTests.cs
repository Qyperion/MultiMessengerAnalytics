using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.SignIn;

public class SignInPageTests(AppPage app) : E2ETest(app), IClassFixture<AppPage>
{
    [E2EFact]
    public async Task ThePageAsItOpens_HoldsTheInvariants()
    {
        // Arrange
        var check = new PageCheck(App, $"page:{SignInPage.Route}");

        // Act
        await BlazorCircuit.OpenAsync(Page, SignInPage.Route);
        await check.CheckAsync(SignInPage.Route);

        // Assert
        check.AssertClean();
    }
}
