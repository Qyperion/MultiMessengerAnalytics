using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

[Collection(NoRetryDelay.Collection)]
public class ChatUsersStepTests
{
    [Fact]
    public async Task RunAsync_ForGroup_FetchesItsRoster()
    {
        // Arrange
        var roster = new DtoChatRoster
        {
            Users = [WorkflowTestFactory.User("alice"), WorkflowTestFactory.User("bob")],
            Participants =
            [
                new DtoChatParticipant { UserId = "alice", Rank = DtoChatParticipantRank.Creator },
                new DtoChatParticipant { UserId = "bob", InviterUserId = "alice", JoinedDate = new DateTime(2026, 1, 5, 10, 0, 0, DateTimeKind.Utc) },
            ],
        };
        var provider = new FakeDataProvider { ChatRosterHandler = (_, _) => Task.FromResult(roster) };
        var appState = WorkflowTestFactory.State(provider);
        var chat = WorkflowTestFactory.Chat("chat-7");
        var step = new ChatUsersStep { AppState = appState, Conversation = ConversationDescriptor.FromChat(chat) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetChatRosterCalls.Should().Be(1);
        provider.ChatRosterChatIds.Should().ContainSingle().Which.Should().Be("chat-7");
        step.People.Roster.Should().BeSameAs(roster);
    }

    [Fact]
    public async Task RunAsync_ForPrivate_SkipsWithoutContactingProvider()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        var dialog = WorkflowTestFactory.Dialog("dlg-1");
        var step = new ChatUsersStep { AppState = appState, Conversation = ConversationDescriptor.FromDialog(dialog) };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetChatRosterCalls.Should().Be(0);
        step.People.Should().BeSameAs(GroupPeople.None);
    }

    [Fact]
    public async Task RunAsync_ForGroupWithoutProvider_SkipsGracefully()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(null!);
        var chat = WorkflowTestFactory.Chat("chat-8");
        var step = new ChatUsersStep { AppState = appState, Conversation = ConversationDescriptor.FromChat(chat) };

        // Act
        var result = await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        result.Should().NotBeNull();
        step.People.Should().BeSameAs(GroupPeople.None);
    }
}
