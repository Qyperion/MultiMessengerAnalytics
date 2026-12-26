using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.E2ETests.Infrastructure;

namespace MultiMessengerAnalytics.E2ETests.Live;

/// <summary>The made-up messenger's account whose every call answers at once, signed in once for the walks under the
/// full profile.</summary>
public sealed class LiveSession : PhoneSession
{
    protected override SyntheticScenario Scenario => SyntheticScenarios.Normal;
}
