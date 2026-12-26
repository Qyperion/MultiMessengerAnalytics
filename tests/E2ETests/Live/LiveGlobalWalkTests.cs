using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;
using MultiMessengerAnalytics.E2ETests.Walk;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Live;

/// <summary>Global statistics of the live messenger's account: a run that reads every chat from the messenger, then
/// every tab of both scopes.</summary>
public class LiveGlobalWalkTests(SyntheticSessionPage<LiveSession> app) : E2ETest(app), IClassFixture<SyntheticSessionPage<LiveSession>>
{
    [E2ETheory]
    [InlineData("private")]
    [InlineData("groups")]
    public async Task EveryTab_OfTheScope_HoldsTheInvariants(string scope)
    {
        // Arrange
        var check = new PageCheck(App, $"live global:{scope}", SyntheticConversationProviderInfo.MessengerDisplayName);
        var walk = new TabWalk(Page, check);
        var subject = $"Global {scope}";

        // Act
        await check.RunAsync(
            async () =>
            {
                await GlobalRun.OpenAsync(Page, check, scope);
                var tabs = await walk.EveryTabAsync(subject, withSwitches: true);
                await walk.ByAddressAsync(subject, tabs);
            },
            () => walk.Where);

        // Assert
        check.AssertClean();
    }
}
