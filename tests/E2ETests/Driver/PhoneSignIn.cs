using MultiMessengerAnalytics.ConversationProvider.Synthetic;

namespace MultiMessengerAnalytics.E2ETests.Driver;

/// <summary>A live sign-in with a phone number, as the sign-in page offers it.</summary>
/// <param name="Messenger">The messenger's card on the sign-in page; its only way in is the phone.</param>
/// <param name="Password">Null for an account that asks for none.</param>
public sealed record PhoneSignIn(string Messenger, string Phone, string Code, string? Password)
{
    /// <summary>The made-up messenger's account of the scenario.</summary>
    public static PhoneSignIn Of(SyntheticScenario scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        return new(
            SyntheticConversationProviderInfo.MessengerDisplayName,
            scenario.Phone,
            SyntheticScenarios.Code,
            scenario.AsksForPassword ? SyntheticScenarios.Password : null);
    }
}
