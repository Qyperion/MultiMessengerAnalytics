using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Serialization;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

[Collection(NoRetryDelay.Collection)]
public class MyConversationsStepTests
{
    [Fact]
    public async Task RunAsync_StampsWhenTheProviderReturnedTheList()
    {
        // Arrange
        var provider = new FakeDataProvider
        {
            UserConversationsHandler = _ => Task.FromResult(new DtoUserConversations { Chats = [WorkflowTestFactory.Chat()] }),
        };
        var appState = WorkflowTestFactory.State(provider);
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 14, 9, 30, 0, TimeSpan.Zero));
        var step = new MyConversationsStep(clock) { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        step.Chats.Should().ContainSingle();
        step.FetchedAtUtc.Should().Be(clock.GetUtcNow().UtcDateTime);
        ((DtoUserConversations)step.GetStepResult()).FetchedAtUtc.Should().Be(step.FetchedAtUtc);
    }

    [Fact]
    public void SetStepResult_RestoresTheFetchTimeOfTheCachedList()
    {
        // Arrange
        var fetchedAtUtc = new DateTime(2026, 7, 10, 8, 42, 0, DateTimeKind.Utc);
        var step = new MyConversationsStep();

        // Act
        step.SetStepResult(new DtoUserConversations { Dialogs = [WorkflowTestFactory.Dialog()], FetchedAtUtc = fetchedAtUtc });

        // Assert
        step.Dialogs.Should().ContainSingle();
        step.FetchedAtUtc.Should().Be(fetchedAtUtc);
    }

    [Fact]
    public void SetStepResult_OfACachedListWithoutSomeKinds_LeavesThemEmpty()
    {
        // Arrange
        // An empty list is not written, and the type skips its constructor on deserialize, so those lists come back null.
        var serializer = new ProtoBufSerializationService();
        var cached = serializer.Deserialize(
            serializer.Serialize(new DtoUserConversations { Dialogs = [WorkflowTestFactory.Dialog()] }), typeof(DtoUserConversations));
        var step = new MyConversationsStep();

        // Act
        step.SetStepResult(cached);

        // Assert
        step.Dialogs.Should().ContainSingle();
        step.Chats.Should().BeEmpty();
        step.Channels.Should().BeEmpty();
    }
}
