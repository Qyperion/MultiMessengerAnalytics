using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;

using System.Runtime.CompilerServices;

namespace MultiMessengerAnalytics.E2ETests.Live;

/// <summary>Signs a class's page in to a scenario's account once, for the tests of a class that share it; signing in to
/// another scenario first drops the page's cookies, so each account keeps its session on the host.</summary>
internal static class LiveSignIn
{
    private static readonly ConditionalWeakTable<IAppPage, SyntheticScenario> SignedIn = [];

    public static async Task AsAsync(IAppPage app, SyntheticScenario scenario)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (SignedIn.TryGetValue(app, out var current) && current == scenario)
            return;

        await app.Context.ClearCookiesAsync();
        await SignInPage.WithPhoneAsync(app.Page, PhoneSignIn.Of(scenario), FirstRunChoices.Default);
        SignedIn.AddOrUpdate(app, scenario);
    }

    /// <summary>Notes the account a test signed the page in to by itself, or switched it to.</summary>
    public static void Noted(IAppPage app, SyntheticScenario scenario) => SignedIn.AddOrUpdate(app, scenario);

    /// <summary>Notes that a test signed the page out.</summary>
    public static void SignedOut(IAppPage app) => SignedIn.Remove(app);
}
