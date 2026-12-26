using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Walk;
using MultiMessengerAnalytics.TestData.Generation;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Live;

/// <summary>The walk of a chat, a group and a channel under the live messenger's full profile: every kind of data and
/// every capability, so the tabs and blocks no file provider ever shows are walked too.</summary>
public class LiveWalkTests(SyntheticSessionPage<LiveSession> app) : E2ETest(app), IClassFixture<SyntheticSessionPage<LiveSession>>
{
    public static TheoryData<string> Subjects => [WalkSubjects.RichChat, WorldGenerator.SmallGroupName, WalkSubjects.SignedChannel];

    [E2ETheory]
    [MemberData(nameof(Subjects))]
    public async Task EveryTab_HoldsTheInvariants(string subject)
    {
        // Act
        var check = await ConversationWalk.EveryTabAsync(
            App,
            $"live:{subject}",
            WalkSubjects.ChatOf(SyntheticWorld.Base, subject),
            inDepth: true,
            SyntheticConversationProviderInfo.MessengerDisplayName);

        // Assert
        check.AssertClean();
    }
}
