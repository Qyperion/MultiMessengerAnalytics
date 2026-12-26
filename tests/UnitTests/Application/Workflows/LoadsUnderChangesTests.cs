using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

/// <summary>What a person does in Settings while a chat loads behind the page.</summary>
public class LoadsUnderChangesTests
{
    private const int MessagesCount = 150;

    private static readonly TimeSpan TokyoOffset = TimeSpan.FromHours(9);

    [Fact]
    public async Task AZoneSavedWhileAGroupWaitsForItsMembers_TellsItsMessagesInTheNewZone()
    {
        // Arrange
        var asked = new TaskCompletionSource();
        var roster = new TaskCompletionSource<DtoChatRoster>();
        var provider = new FakeDataProvider
        {
            ChatRosterHandler = (_, _) =>
            {
                asked.TrySetResult();
                return roster.Task;
            },
        };
        var appState = WorkflowTestFactory.State(provider);
        appState.SessionId = "session-changes";
        appState.User = WorkflowTestFactory.User();
        appState.Chats = [WorkflowTestFactory.Chat("chat-1", messagesCount: MessagesCount)];
        WorkflowTestFactory.ServeMessages(provider, appState, new() { ["chat-1"] = MessagesCount });
        using var host = WorkflowTestHost.Start(workflows => workflows.RegisterWorkflow<DialogLoadingWorkflow, DialogLoadingRun>());
        var workflowId = await host.Host.StartWorkflow(
            DialogLoadingWorkflow.WorkflowId,
            new DialogLoadingRun { AppState = appState, Conversation = appState.AllConversations.Single() });
        await host.PublishWhenAwaitedAsync(nameof(MainDashboardWorkflow), appState.CircuitId, appState.CircuitId);
        await asked.Task.WaitAsync(TestContext.Current.CancellationToken);

        // Act
        appState.UserPrincipal = UserPrincipal.FromClaims([new Claim(CustomClaimTypes.Timezone, "Asia/Tokyo")]);
        appState.Residency.ClearCalculatedStatistics();
        roster.SetResult(new DtoChatRoster { Users = [WorkflowTestFactory.User("member-1")] });
        await host.WaitForCompletionAsync(workflowId);

        // Assert
        var statistics = appState.Residency.GetStatistics("chat-1");
        statistics.Should().NotBeNull();
        statistics.Messages.Should().HaveCount(MessagesCount);
        statistics.Messages.First().Date.Should().Be(WorkflowTestFactory.BaseDate.AddMinutes(1) + TokyoOffset);
        statistics.Users.Should().Contain(user => user.Id == "member-1" && user.FirstName == "member-1");
        appState.Residency.GetChatRoster("chat-1").Should().BeSameAs(await roster.Task);
    }
}
