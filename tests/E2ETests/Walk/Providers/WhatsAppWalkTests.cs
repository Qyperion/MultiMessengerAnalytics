using MultiMessengerAnalytics.E2ETests.Infrastructure;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Walk.Providers;

public class WhatsAppWalkTests(SessionPage<WhatsAppSession> app) : E2ETest(app), IClassFixture<SessionPage<WhatsAppSession>>
{
    public static TheoryData<string> Chats => ProviderSubjects.WhatsApp.Chats;

    [E2ETheory]
    [MemberData(nameof(Chats))]
    public async Task EveryTab_HoldsTheInvariants_AndNoneStandsForDataTheSourceDoesNotTell(string chat)
    {
        // Act
        var check = await ProviderSubjects.WhatsApp.WalkAsync(App, chat);

        // Assert
        check.AssertClean();
    }

    [E2EFact]
    public async Task AGlobalRun_AndEveryTabOfItsScopes_HoldTheInvariants()
    {
        // Act
        var check = await ProviderSubjects.WhatsApp.GlobalAsync(App);

        // Assert
        check.AssertClean();
    }
}
