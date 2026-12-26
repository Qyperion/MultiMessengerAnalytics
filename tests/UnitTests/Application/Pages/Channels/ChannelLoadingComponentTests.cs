using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Channels;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Channels;

public class ChannelLoadingComponentTests
{
    [Fact]
    public async Task ResidentChannel_ForwardsToStatistics_OnlyOnceTheNewPostsCheckSettles()
    {
        // Forwarding while the check is pending would show the snapshot the start is about to drop and reload.

        // Arrange
        var newPostsCheck = new TaskCompletionSource();
        var orchestrator = new RecordingOrchestrator { ChannelLoadingStart = newPostsCheck.Task };
        var appState = new ScopedAppState { Channels = [WorkflowTestFactory.Channel("channel-1")] };
        appState.Residency.MarkEmptyConversation(ResidencyKeys.ForChannel("channel-1"), EmptyConversationKind.NoMessages);
        var component = new TestChannelLoadingComponent();
        component.SetDependencies(appState, orchestrator, "channel-1");

        // Act
        var initialization = component.InitializeAsync();

        // Assert
        component.IsCheckingForNewPostsValue.Should().BeTrue();
        component.ReadyForStatisticsValue.Should().BeFalse();

        newPostsCheck.SetResult();
        await initialization;

        orchestrator.StartChannelLoadingCalls.Should().Be(1);
        component.IsCheckingForNewPostsValue.Should().BeFalse();
        component.ReadyForStatisticsValue.Should().BeTrue();
    }

    [Fact]
    public async Task ProcessingGif_WaitsForThePostsAndTheNewPostsCheck()
    {
        // Arrange
        var newPostsCheck = new TaskCompletionSource();
        var orchestrator = new RecordingOrchestrator { ChannelLoadingStart = newPostsCheck.Task };
        var appState = new ScopedAppState { Channels = [WorkflowTestFactory.Channel("channel-1")] };
        var component = new TestChannelLoadingComponent();
        component.SetDependencies(appState, orchestrator, "channel-1");

        // Act
        var initialization = component.InitializeAsync();
        var whileDownloading = component.IsCalculatingStatisticsValue;
        appState.Residency.MarkMessagesAssembled(ResidencyKeys.ForChannel("channel-1"));
        var whileCheckingNewPosts = component.IsCalculatingStatisticsValue;
        newPostsCheck.SetResult();
        await initialization;

        // Assert
        whileDownloading.Should().BeFalse();
        whileCheckingNewPosts.Should().BeFalse();
        component.IsCalculatingStatisticsValue.Should().BeTrue();
    }

    [Theory]
    [InlineData(2, "200 / 3,950 posts")]
    [InlineData(40, "3,950 / 3,950 posts")]
    public void DownloadStatus_CountsRealPosts_NotWholeChunks(int loadedChunks, string expected)
    {
        // Arrange
        var appState = new ScopedAppState { Channels = [WorkflowTestFactory.Channel("channel-1", messagesCount: 3950)] };
        var key = ResidencyKeys.ForChannel("channel-1");
        appState.Residency.TryClaimMessageChunks(key);
        for (int i = 0; i < loadedChunks; i++)
            appState.Residency.AppendMessageChunk(key, new MessageChunk([]));
        var component = new TestChannelLoadingComponent();
        component.SetDependencies(appState, new RecordingOrchestrator(), "channel-1");

        using var _ = CultureScope.Invariant();

        // Act
        var status = component.MessagesLoadingStatusValue;

        // Assert
        status.Should().Be(expected);
    }

    [Fact]
    public void DownloadStatus_OnceDownloaded_KeepsTheFullCountWhileStatisticsAreCalculated()
    {
        // Arrange — the chunk counters are freed once the corpus is assembled, so the count must not fall back to empty.
        var appState = new ScopedAppState { Channels = [WorkflowTestFactory.Channel("channel-1", messagesCount: 3950)] };
        appState.Residency.MarkMessagesAssembled(ResidencyKeys.ForChannel("channel-1"));
        var component = new TestChannelLoadingComponent();
        component.SetDependencies(appState, new RecordingOrchestrator(), "channel-1");

        using var _ = CultureScope.Invariant();

        // Act
        var status = component.MessagesLoadingStatusValue;

        // Assert
        status.Should().Be("3,950 / 3,950 posts");
    }

    [Fact]
    public void NotInListHeading_ForAChannelTheLoadedListsDoNotHold_SaysSoAndPointsToChannels()
    {
        // Arrange
        var appState = new ScopedAppState { Channels = [WorkflowTestFactory.Channel("channel-1")], IsConversationListLoaded = true };
        var component = new TestChannelLoadingComponent();

        // Act
        component.SetDependencies(appState, new RecordingOrchestrator(), "left-channel");

        // Assert
        component.NotInListHeadingValue.Should().Be("This channel is not in your chat list");
        component.ListsToLookInValue.Should().Equal(ConversationLists.Channels);
    }

    private sealed class TestChannelLoadingComponent : ChannelLoadingComponent
    {
        public void SetDependencies(ScopedAppState appState, IWorkflowOrchestrator orchestrator, string channelId)
        {
            AppState = appState;
            Orchestrator = orchestrator;
            ChannelId = channelId;
        }

        protected override bool IsPrerendering => false;

        public Task InitializeAsync() => OnParametersSetAsync();

        public bool IsCheckingForNewPostsValue => IsCheckingForNewMessages;

        public bool ReadyForStatisticsValue => ReadyForStatistics;

        public string? MessagesLoadingStatusValue => MessagesLoadingStatus;

        public bool IsCalculatingStatisticsValue => IsCalculatingStatistics;

        public string? NotInListHeadingValue => NotInListHeading;

        public IReadOnlyList<DialogListLink> ListsToLookInValue => ListsToLookIn;
    }
}
