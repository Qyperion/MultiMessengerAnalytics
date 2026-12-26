using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

/// <summary>A reloaded page and a second tab are circuits of their own under one session.</summary>
public class ScoutingOfTwoCircuitsTests
{
    private const string SessionId = "session-1";
    private const int MessagesCount = 42;

    [Fact]
    public async Task APageReloadedWhileItsListsLoad_CountsItsChats_ThoughTheListsOfThePageBeforeCameFirst()
    {
        // Arrange
        var firstList = new TaskCompletionSource<DtoUserConversations>();
        var secondList = new TaskCompletionSource<DtoUserConversations>();
        using var host = WorkflowTestHost.Start(
            workflows =>
            {
                workflows.RegisterWorkflow<MainDashboardWorkflow, ScopedAppState>();
                workflows.RegisterWorkflow<DialogListWorkflow, ScopedAppState>();
                workflows.RegisterWorkflow<GroupListWorkflow, ScopedAppState>();
                workflows.RegisterWorkflow<ChannelListWorkflow, ScopedAppState>();
            },
            services => services.AddSingleton<ISessionStore>(new InMemorySessionStore(new SessionInfo { SessionId = SessionId })));
        var orchestrator = new WorkflowOrchestrator(host.Host, new GlobalSummaryStore(() => new FakeCacheService()));
        var first = await OpenListsAsync(host, orchestrator, firstList.Task);
        var reloaded = await OpenListsAsync(host, orchestrator, secondList.Task);

        // Act
        firstList.SetResult(Lists());
        await host.WaitUntilAsync(() => IsCounted(first), "the counts of the first page");
        secondList.SetResult(Lists());
        await host.WaitUntilAsync(() => IsCounted(reloaded), "the counts of the reloaded page");

        // Assert
        reloaded.DialogScoutingQueue.Should().BeEmpty();
        reloaded.LoadedPhotoDialogIds.Should().HaveCount(reloaded.Dialogs.Length);
    }

    // As the frame does for a new circuit of the session, and then each list page.
    private static async Task<ScopedAppState> OpenListsAsync(WorkflowTestHost host, WorkflowOrchestrator orchestrator, Task<DtoUserConversations> lists)
    {
        var messenger = new FakeDataProvider
        {
            UserInfoHandler = _ => Task.FromResult(WorkflowTestFactory.User()),
            UserConversationsHandler = _ => lists,
        };
        for (var call = 0; call < 4; call++)
            messenger.CountHandlers.Enqueue((_, _) => Task.FromResult(MessagesCount));

        var appState = WorkflowTestFactory.State(messenger);
        appState.SessionId = SessionId;
        await orchestrator.StartDashboardAsync(appState);
        await orchestrator.StartDialogScoutingAsync(appState);
        await orchestrator.StartGroupScoutingAsync(appState);
        await orchestrator.StartChannelScoutingAsync(appState);
        await host.WaitForSubscriptionsAsync(nameof(MainDashboardWorkflow), appState.CircuitId, count: 3);
        return appState;
    }

    private static DtoUserConversations Lists() => new()
    {
        Dialogs = [WorkflowTestFactory.Dialog("dialog-a"), WorkflowTestFactory.Dialog("dialog-b")],
        Chats = [WorkflowTestFactory.Chat()],
        Channels = [WorkflowTestFactory.Channel()],
    };

    private static bool IsCounted(ScopedAppState appState) =>
        appState.Dialogs is { Length: > 0 } dialogs && dialogs.All(dialog => dialog.MessagesCount == MessagesCount)
        && appState.Chats.All(chat => chat.MessagesCount == MessagesCount)
        && appState.Channels.All(channel => channel.MessagesCount == MessagesCount)
        && !appState.IsAnyScoutingInProgress;
}
