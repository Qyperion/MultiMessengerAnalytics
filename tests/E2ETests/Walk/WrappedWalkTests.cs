using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests.Walk;

public class WrappedWalkTests(SessionPage<SmallWorldSession> app) : E2ETest(app), IClassFixture<SessionPage<SmallWorldSession>>
{
    [E2EFact]
    public async Task EverySlideOfEveryYear_HoldsTheInvariants()
    {
        // Arrange
        var check = new PageCheck(App, "wrapped");
        var walk = new WrappedWalk(Page, check);

        // Act
        await check.RunAsync(
            () => walk.EverySlideOfEveryYearAsync(WalkSubjects.ChatOf(WalkSubjects.SmallWorld, WalkSubjects.RichChat)),
            () => walk.Where);

        // Assert
        check.AssertClean();
    }
}
