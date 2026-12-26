using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.E2ETests.Driver;
using MultiMessengerAnalytics.E2ETests.Infrastructure;
using MultiMessengerAnalytics.E2ETests.Invariants;
using MultiMessengerAnalytics.E2ETests.Walk;
using MultiMessengerAnalytics.TestData.Scenario;

using Xunit;

using static Microsoft.Playwright.Assertions;

namespace MultiMessengerAnalytics.E2ETests.Live;

/// <summary>Loads that fail with an error no retry helps, on a host of its own: the host logs each failure as an error,
/// which a walk on the shared test host would take for its own fault.</summary>
public class LiveFailureTests(OwnSyntheticHostPage app) : E2ETest(app), IClassFixture<OwnSyntheticHostPage>
{
    private const string ChatHeading = "This chat could not be loaded";
    private const string ListHeading = "Your chat list could not be loaded";

    private static readonly Chat FailingChat = LiveChats.WithPartner(SyntheticScenarios.FailingChatPartner.FirstName);
    private static readonly Chat AnotherChat = LiveChats.WithPartner("Eva");

    [E2EFact]
    public async Task AChatThatFailsFirst_SaysWhy_AndTryAgainReachesItsStatistics_WhileTheOtherChatsOpen()
    {
        // Arrange
        await LiveSignIn.AsAsync(App, SyntheticScenarios.ChatFailsFirst);
        await BlazorCircuit.OpenAsync(Page, WalkSubjects.StatisticsRoute(FailingChat));
        await Expect(LoadFailure.Heading(Page)).ToHaveTextAsync(ChatHeading);
        await Expect(LoadFailure.Reason(Page)).ToHaveTextAsync("The load stopped with an error: The history of this chat failed on its first read.");
        var another = await Context.NewPageAsync();
        await LiveChats.OpenStatisticsAsync(another, AnotherChat);
        await another.CloseAsync();

        // Act
        await LoadFailure.TryAgain(Page).ClickAsync();

        // Assert
        await StatTree.WaitUntilShownAsync(Page);
    }

    [E2EFact]
    public async Task AChatThatAlwaysFails_SaysWhyAgainAfterTryAgain_AndThePageStillLeadsOn()
    {
        // Arrange
        await LiveSignIn.AsAsync(App, SyntheticScenarios.ChatFailsAlways);
        await BlazorCircuit.OpenAsync(Page, WalkSubjects.StatisticsRoute(FailingChat));
        await Expect(LoadFailure.Heading(Page)).ToHaveTextAsync(ChatHeading);
        var log = await Context.NewPageAsync();
        var readsBefore = await ApiLog.CountAsync(log, ApiLog.HistoryPage);

        // Act
        await LoadFailure.TryAgain(Page).ClickAsync();
        await Expect(LoadFailure.Reason(Page)).ToHaveTextAsync("The load stopped with an error: The history of this chat always fails.");
        // The page says the same before the new read fails as after, so the log is read until the read shows in it.
        var readsAfter = readsBefore;
        for (var reading = 0; reading < 5 && readsAfter == readsBefore; reading++)
            readsAfter = await ApiLog.CountAsync(log, ApiLog.HistoryPage);
        await log.CloseAsync();
        await LoadFailure.ListLink(Page, "Private chats").ClickAsync();

        // Assert
        Assert.True(readsAfter > readsBefore, "Try again did not ask for the chat's history again.");
        await Expect(ConversationList.Row(Page, AnotherChat.Name)).ToBeVisibleAsync();
    }

    [E2EFact]
    public async Task AnErrorTheProviderDoesNotWord_IsAServerViolation_AndTheListSaysWhyWithTryAgain()
    {
        // Arrange
        var check = new PageCheck(App, "control:server");

        // Act
        await LiveSignIn.AsAsync(App, SyntheticScenarios.UnexpectedFailure);
        await Expect(LoadFailure.ListAlert(Page)).ToContainTextAsync(ListHeading);
        await check.CheckAsync("home after the sign-in");
        await LoadFailure.ListTryAgain(Page).ClickAsync();
        await Expect(LoadFailure.ListAlert(Page)).ToContainTextAsync(ListHeading);

        // Assert
        await Expect(LoadFailure.ListAlert(Page)).ToContainTextAsync("The load stopped with an error: The conversation list broke in a way no provider words.");
        Assert.Contains(check.Found, violation => violation.Invariant == Invariant.Server);
        Assert.DoesNotContain(check.Found, violation => violation.Invariant == Invariant.Content);
    }
}
