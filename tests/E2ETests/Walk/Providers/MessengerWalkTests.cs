using MultiMessengerAnalytics.E2ETests.Infrastructure;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Walk.Providers;

public class MessengerWalkTests(SessionPage<MessengerSession> app) : E2ETest(app), IClassFixture<SessionPage<MessengerSession>>
{
    public static TheoryData<string> Chats => ProviderSubjects.Messenger.Chats;

    [E2ETheory]
    [MemberData(nameof(Chats))]
    public async Task EveryTab_HoldsTheInvariants_AndNoneStandsForDataTheSourceDoesNotTell(string chat)
    {
        // Act
        var check = await ProviderSubjects.Messenger.WalkAsync(App, chat);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task AGlobalRun_AndEveryTabOfItsScopes_HoldTheInvariants()
    {
        // Act
        var check = await ProviderSubjects.Messenger.GlobalAsync(App);

        // Assert
        check.AssertClean();
    }
}
