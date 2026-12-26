using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows;

/// <summary>The subscriber tier exposes neither a roster nor reactor identities for a channel.</summary>
[Collection(NoRetryDelay.Collection)]
public class ChannelLoadingBranchesTests
{
    [Fact]
    public async Task ChatUsersStep_ForChannel_NeverRequestsARoster()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        var channel = WorkflowTestFactory.Channel("channel-1");
        var conversation = ConversationDescriptor.FromChannel(channel);
        var step = new ChatUsersStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetChatRosterCalls.Should().Be(0);
        step.People.Should().BeSameAs(GroupPeople.None);
    }

    [Fact]
    public async Task FetchReactionIdentitiesStep_ForChannel_NeverRequestsReactorIdentities()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var channel = WorkflowTestFactory.Channel("channel-1");
        var appState = WorkflowTestFactory.State(provider, new FakeCacheService(),
            UserSettings.FetchReactionIdentities | UserSettings.EnableCaching | UserSettings.CacheMessages);
        var reacted = new DtoMessage
        {
            MessageId = "10",
            FromId = "channel-1",
            Date = WorkflowTestFactory.BaseDate,
            Reactions = [new DtoReaction { Emoji = "👍", Count = 3 }],
        };
        var conversation = ConversationDescriptor.FromChannel(channel);
        appState.Residency.TryClaimMessageChunks(conversation.ResidencyKey);
        appState.Residency.AppendMessageChunk(conversation.ResidencyKey, new MessageChunk([reacted]));
        var step = new FetchReactionIdentitiesStep { AppState = appState, Conversation = conversation };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessageReactorsCalls.Should().Be(0);
        reacted.ReactorsFetched.Should().BeFalse();
    }

    [Fact]
    public async Task CalculateStatisticsStep_ForChannel_PublishesTheChannelAggregateNotDialogStatistics()
    {
        // Arrange
        var appState = WorkflowTestFactory.State(new FakeDataProvider());
        appState.User = WorkflowTestFactory.User("me");
        var channel = WorkflowTestFactory.Channel("channel-1", title: "A Channel");
        var conversation = ConversationDescriptor.FromChannel(channel);
        var step = WorkflowTestFactory.AnalysisStep(appState, conversation, [
            new Message
            {
                MessageId = "p1",
                FromId = "channel-1",
                Date = new DateTime(2026, 5, 1, 9, 0, 0),
                Text = "hello",
                IsPost = true,
            },
        ]);

        // Act
        var result = await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        result.Should().NotBeNull();
        appState.Residency.HasStatistics(conversation.ResidencyKey).Should().BeFalse();
        appState.Residency.HasChannelStatistics(conversation.ResidencyKey).Should().BeTrue();
        appState.Residency.IsEmptyConversation(conversation.ResidencyKey).Should().BeFalse();
    }
}
