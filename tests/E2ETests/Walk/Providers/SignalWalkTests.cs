using MultiMessengerAnalytics.E2ETests.Infrastructure;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Walk.Providers;

public class SignalWalkTests(SessionPage<SignalSession> app) : E2ETest(app), IClassFixture<SessionPage<SignalSession>>
{
    public static TheoryData<string> Chats => ProviderSubjects.Signal.Chats;

    [E2ETheory]
    [MemberData(nameof(Chats))]
    public async Task EveryTab_HoldsTheInvariants_AndNoneStandsForDataTheSourceDoesNotTell(string chat)
    {
        // Act
        var check = await ProviderSubjects.Signal.WalkAsync(App, chat);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task AGlobalRun_AndEveryTabOfItsScopes_HoldTheInvariants()
    {
        // Act
        var check = await ProviderSubjects.Signal.GlobalAsync(App);

        // Assert
        check.AssertClean();
    }
}
