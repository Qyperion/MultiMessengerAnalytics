using MultiMessengerAnalytics.E2ETests.Infrastructure;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Walk.Providers;

public class InstagramWalkTests(SessionPage<InstagramSession> app) : E2ETest(app), IClassFixture<SessionPage<InstagramSession>>
{
    public static TheoryData<string> Chats => ProviderSubjects.Instagram.Chats;

    [E2ETheory]
    [MemberData(nameof(Chats))]
    public async Task EveryTab_HoldsTheInvariants_AndNoneStandsForDataTheSourceDoesNotTell(string chat)
    {
        // Act
        var check = await ProviderSubjects.Instagram.WalkAsync(App, chat);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task AGlobalRun_AndEveryTabOfItsScopes_HoldTheInvariants()
    {
        // Act
        var check = await ProviderSubjects.Instagram.GlobalAsync(App);

        // Assert
        check.AssertClean();
    }
}
