using Microsoft.Playwright;

using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.E2ETests.Driver;

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>An account of the made-up live messenger, signed in with its phone number on the test host.</summary>
public abstract class PhoneSession : SignedInSession
{
    protected abstract SyntheticScenario Scenario { get; }

    protected sealed override Task SignInAsync(IPage page) => SignInPage.WithPhoneAsync(page, PhoneSignIn.Of(Scenario), FirstRunChoices.Default);
}
