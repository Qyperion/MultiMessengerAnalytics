using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.TestData.Worlds;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Walk;

public class EdgeCaseWalkTests(SessionPage<EdgeCaseSession> app) : E2ETest(app), IClassFixture<SessionPage<EdgeCaseSession>>
{
    public static TheoryData<string> Chats => WalkSubjects.OfEdgeCases;

    [E2ETheory]
    [MemberData(nameof(Chats))]
    public async Task EveryTab_HoldsTheInvariants(string chat)
    {
        // Act
        var check = await ConversationWalk.EveryTabAsync(App, $"edge case:{chat}", WalkSubjects.ChatOf(EdgeCases.World(), chat), inDepth: false, WalkSubjects.Messenger);

        // Assert
        check.AssertClean();
    }
}
