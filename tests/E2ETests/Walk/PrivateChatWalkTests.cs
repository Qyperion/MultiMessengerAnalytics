using MultiMessengerAnalytics.E2ETests.Infrastructure;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Walk;

public class PrivateChatWalkTests(SessionPage<SmallWorldSession> app) : E2ETest(app), IClassFixture<SessionPage<SmallWorldSession>>
{
    public static TheoryData<string> Subjects => WalkSubjects.PrivateChats;

    [E2ETheory]
    [MemberData(nameof(Subjects))]
    public async Task EveryTab_HoldsTheInvariants(string subject)
    {
        // Act
        var check = await ConversationWalk.OfSmallWorldAsync(App, subject);

        // Assert
        check.AssertClean();
    }
}
