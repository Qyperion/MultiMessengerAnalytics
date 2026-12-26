using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs;

public class DialogLoadingComponentTests
{
    [Fact]
    public async Task OnInitializedAsync_WhilePrerendering_DoesNotStartWorkflow()
    {
        // Arrange
        var orchestrator = new RecordingOrchestrator();
        var dialog = CreateDialog("dialog-1");
        var component = CreateComponent(orchestrator, "dialog-1", dialog);
        component.Prerendering = true;

        // Act
        await component.InitializeAsync();

        // Assert
        orchestrator.StartDialogLoadingCalls.Should().Be(0);
    }

    [Fact]
    public async Task OnInitializedAsync_WithMissingDialog_DoesNotStartWorkflow()
    {
        // Arrange
        var orchestrator = new RecordingOrchestrator();
        var component = CreateComponent(orchestrator, "missing-dialog");

        // Act
        await component.InitializeAsync();

        // Assert
        orchestrator.StartDialogLoadingCalls.Should().Be(0);
    }

    [Fact]
    public async Task DialogArrivingAfterInit_StartsWorkflowExactlyOnce()
    {
        // Cold start: the page initializes before the dashboard workflow fills AppState.Dialogs.

        // Arrange
        var orchestrator = new RecordingOrchestrator();
        var appState = new ScopedAppState();
        var component = new TestDialogLoadingComponent();
        component.SetDependencies(appState, orchestrator, "dialog-1");

        // Act
        await component.InitializeAsync();

        // Assert
        orchestrator.StartDialogLoadingCalls.Should().Be(0);

        appState.Dialogs = [CreateDialog("dialog-1")];

        await component.RaiseSubscribedChangeAsync();
        await component.RaiseSubscribedChangeAsync();

        orchestrator.StartDialogLoadingCalls.Should().Be(1);
    }

    [Fact]
    public async Task ResidentDialog_ForwardsToStatistics_OnlyOnceTheNewMessagesCheckSettles()
    {
        // Forwarding while the check is pending would show the snapshot the start is about to drop and reload.

        // Arrange
        var newMessagesCheck = new TaskCompletionSource();
        var orchestrator = new RecordingOrchestrator { DialogLoadingStart = newMessagesCheck.Task };
        var appState = new ScopedAppState { Dialogs = [CreateDialog("dialog-1")] };
        appState.Residency.MarkEmptyConversation("dialog-1", EmptyConversationKind.NoMessages);
        var component = new TestDialogLoadingComponent();
        component.SetDependencies(appState, orchestrator, "dialog-1");

        // Act
        var initialization = component.InitializeAsync();

        // Assert
        component.IsCheckingForNewMessagesValue.Should().BeTrue();
        component.ReadyForStatisticsValue.Should().BeFalse();

        newMessagesCheck.SetResult();
        await initialization;

        component.IsCheckingForNewMessagesValue.Should().BeFalse();
        component.ReadyForStatisticsValue.Should().BeTrue();
    }

    // Blazor keeps the page across a move between two chats' loading pages: the chat finder, Back and Forward.
    [Fact]
    public async Task MovedToAnotherChat_ShowsThatChat_AndStartsItsLoad()
    {
        // Arrange
        var orchestrator = new RecordingOrchestrator();
        var first = new DtoDialog { Id = "dialog-1", Recipient = new DtoUser { Id = "user-1", FirstName = "Anna" } };
        var second = new DtoDialog { Id = "dialog-2", Recipient = new DtoUser { Id = "user-2", FirstName = "Boris" } };
        var component = CreateComponent(orchestrator, "dialog-1", first, second);
        await component.InitializeAsync();

        // Act
        await component.MoveToAsync("dialog-2");
        await component.MoveToAsync("dialog-1");

        // Assert
        component.TitleValue.Should().Be("Anna");
        orchestrator.StartedDialogs.Should().Equal("dialog-1", "dialog-2", "dialog-1");
    }

    [Fact]
    public async Task MovedToAnotherChat_ACheckOfTheChatBeforeThatEndsLater_SettlesNothingOfThisOne()
    {
        // Arrange
        var firstCheck = new TaskCompletionSource();
        var secondCheck = new TaskCompletionSource();
        var orchestrator = new RecordingOrchestrator { DialogLoadingStart = firstCheck.Task };
        var component = CreateComponent(orchestrator, "dialog-1", CreateDialog("dialog-1"), CreateDialog("dialog-2"));
        var firstVisit = component.InitializeAsync();
        orchestrator.DialogLoadingStart = secondCheck.Task;
        var secondVisit = component.MoveToAsync("dialog-2");

        // Act
        firstCheck.SetResult();
        await firstVisit;
        var afterTheFirst = component.IsCheckingForNewMessagesValue;
        secondCheck.SetResult();
        await secondVisit;

        // Assert
        afterTheFirst.Should().BeTrue();
        component.IsCheckingForNewMessagesValue.Should().BeFalse();
    }

    [Fact]
    public async Task MovedToAnotherChat_ItsTimeLeft_IsCountedFromItsOwnFirstChunk()
    {
        // Arrange
        const int chunks = 60;
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));
        DtoDialog[] dialogs = [CreateDialog("dialog-1"), CreateDialog("dialog-2")];
        var appState = new ScopedAppState { Dialogs = dialogs };
        foreach (var dialog in dialogs)
        {
            dialog.MessagesCount = chunks * ProviderLimits.MessagePageSize;
            appState.Residency.TryClaimMessageChunks(dialog.Id);
            appState.Residency.SetExpectedChunks(dialog.Id, chunks, networkChunks: chunks);
        }

        var component = new TestDialogLoadingComponent();
        component.SetDependencies(appState, new RecordingOrchestrator(), "dialog-1", clock);
        await component.InitializeAsync();
        _ = component.StageValue;
        clock.Advance(TimeSpan.FromMinutes(5));
        for (var chunk = 0; chunk < chunks / 2; chunk++)
            appState.Residency.AppendMessageChunk("dialog-2", new MessageChunk([]));

        // Act
        await component.MoveToAsync("dialog-2");

        // Assert
        component.StageValue.Should().Be("Loading chat…");
    }

    [Fact]
    public void PhotoSrc_ForGroupWithPhoto_ReturnsTheGroupPhoto()
    {
        // A group has no recipient, so the photo must come off the conversation descriptor.

        // Arrange
        var chat = new DtoChat
        {
            Id = "group-1",
            Title = "Group One",
            Photo = new DtoPhoto { PhotoSrc = "data:image/png;base64,groupphoto" },
        };
        var component = new TestDialogLoadingComponent();

        // Act
        component.SetDependencies(new ScopedAppState { Chats = [chat] }, new RecordingOrchestrator(), "group-1");

        // Assert
        component.IsGroupValue.Should().BeTrue();
        component.PhotoSrcValue.Should().Be("data:image/png;base64,groupphoto");
    }

    [Fact]
    public void PhotoSrc_ForPrivateDialog_ReturnsTheRecipientPhoto()
    {
        // Arrange
        var dialog = new DtoDialog
        {
            Id = "dialog-1",
            Recipient = new DtoUser
            {
                Id = "dialog-1-user",
                FirstName = "Test",
                Photo = new DtoPhoto { PhotoSrc = "data:image/png;base64,userphoto" },
            },
        };
        var component = new TestDialogLoadingComponent();

        // Act
        component.SetDependencies(new ScopedAppState { Dialogs = [dialog] }, new RecordingOrchestrator(), "dialog-1");

        // Assert
        component.IsGroupValue.Should().BeFalse();
        component.PhotoSrcValue.Should().Be("data:image/png;base64,userphoto");
    }

    [Fact]
    public void Title_ForANamelessPartner_WritesTheIdOut()
    {
        // Arrange
        var dialog = new DtoDialog { Id = TestPeople.NamelessMemberId, Recipient = new DtoUser { Id = TestPeople.NamelessMemberId } };
        var component = new TestDialogLoadingComponent();

        // Act
        component.SetDependencies(new ScopedAppState { Dialogs = [dialog] }, new RecordingOrchestrator(), TestPeople.NamelessMemberId);

        // Assert
        component.TitleValue.Should().Be($"No name · {TestPeople.NamelessMemberId}");
    }

    [Theory]
    [InlineData(false, false, "Private chats", "/dialogs")]
    [InlineData(false, true, "Bots", "/bots")]
    [InlineData(true, false, "Groups", "/groups")]
    public void ParentList_LeadsBackToTheListTheChatIsOpenedFrom(bool isGroup, bool isBot, string title, string route)
    {
        // Arrange
        var appState = isGroup
            ? new ScopedAppState { Chats = [new DtoChat { Id = "chat-1", Title = "Group One" }] }
            : new ScopedAppState
            {
                Dialogs = [new DtoDialog { Id = "chat-1", Recipient = new DtoUser { Id = "user-1", FirstName = "Test", IsBot = isBot } }],
            };
        var component = new TestDialogLoadingComponent();

        // Act
        component.SetDependencies(appState, new RecordingOrchestrator(), "chat-1");

        // Assert
        (component.ParentListValue.Title, component.ParentListValue.Route).Should().Be((title, route));
    }

    [Fact]
    public void NotInListHeading_ForAnIdTheLoadedListsDoNotHold_SaysSoAndPointsToBothLists()
    {
        // Arrange
        var appState = new ScopedAppState { Dialogs = [CreateDialog("dialog-1")], IsConversationListLoaded = true };
        var component = new TestDialogLoadingComponent();

        // Act
        component.SetDependencies(appState, new RecordingOrchestrator(), "deleted-chat");

        // Assert
        component.NotInListHeadingValue.Should().Be("This chat is not in your chat list");
        component.ListsToLookInValue.Should().Equal(ConversationLists.PrivateChats, ConversationLists.Groups);
    }

    [Fact]
    public void NotInListHeading_ForAChatTheListsHold_IsNull()
    {
        // Arrange
        var appState = new ScopedAppState { Dialogs = [CreateDialog("dialog-1")], IsConversationListLoaded = true };
        var component = new TestDialogLoadingComponent();

        // Act
        component.SetDependencies(appState, new RecordingOrchestrator(), "dialog-1");

        // Assert
        component.NotInListHeadingValue.Should().BeNull();
    }

    [Fact]
    public void NotInListHeading_WhileTheListsLoad_IsNull()
    {
        // Arrange
        var component = new TestDialogLoadingComponent();

        // Act
        component.SetDependencies(new ScopedAppState(), new RecordingOrchestrator(), "dialog-1");

        // Assert
        component.NotInListHeadingValue.Should().BeNull();
    }

    [Fact]
    public async Task AFailedLoad_ShowsItsReason_AndTryAgainStartsItOnceMore()
    {
        // Arrange
        var orchestrator = new RecordingOrchestrator();
        var appState = new ScopedAppState { Dialogs = [CreateDialog("dialog-1")], IsConversationListLoaded = true };
        var component = new TestDialogLoadingComponent();
        component.SetDependencies(appState, orchestrator, "dialog-1");
        await component.InitializeAsync();

        // Act
        appState.Residency.RecordLoadFailure("dialog-1", "The load stopped with an error: CHANNEL_PRIVATE");
        var shown = (component.FailureHeadingValue, component.FailureReasonValue);
        await component.ClickTryAgainAsync();

        // Assert
        shown.Should().Be(("This chat could not be loaded", "The load stopped with an error: CHANNEL_PRIVATE"));
        orchestrator.StartDialogLoadingCalls.Should().Be(2);
        orchestrator.StartDashboardCalls.Should().Be(0);
    }

    // As a time zone saved while the chat was being analyzed leaves it.
    [Fact]
    public async Task ALoadThatEndedWithoutAResult_IsStartedAnew()
    {
        // Arrange
        var orchestrator = new RecordingOrchestrator();
        var appState = new ScopedAppState { Dialogs = [CreateDialog("dialog-1")], IsConversationListLoaded = true };
        var component = new TestDialogLoadingComponent();
        component.SetDependencies(appState, orchestrator, "dialog-1");
        await component.InitializeAsync();

        // Act
        appState.Residency.ClearDialogLoadState("dialog-1");
        await component.RaiseSubscribedChangeAsync();
        await component.RaiseSubscribedChangeAsync();

        // Assert
        orchestrator.StartedDialogs.Should().Equal("dialog-1", "dialog-1");
    }

    [Fact]
    public async Task AChatListThatDidNotLoad_IsWhatThePageSaysAndTriesAgain()
    {
        // Arrange
        var orchestrator = new RecordingOrchestrator();
        var appState = new ScopedAppState { DashboardFailure = "The connection kept breaking." };
        var component = new TestDialogLoadingComponent();
        component.SetDependencies(appState, orchestrator, "dialog-1");
        await component.InitializeAsync();

        // Act
        var shown = (component.FailureHeadingValue, component.FailureReasonValue);
        await component.ClickTryAgainAsync();

        // Assert
        shown.Should().Be(("Your chat list could not be loaded", "The connection kept breaking."));
        orchestrator.StartDashboardCalls.Should().Be(1);
        orchestrator.StartDialogLoadingCalls.Should().Be(0);
    }

    private static TestDialogLoadingComponent CreateComponent(
        IWorkflowOrchestrator orchestrator,
        string dialogId,
        params DtoDialog[] dialogs)
    {
        var component = new TestDialogLoadingComponent();
        component.SetDependencies(new ScopedAppState { Dialogs = dialogs }, orchestrator, dialogId);
        return component;
    }

    [Fact]
    public async Task ProcessingGif_WaitsForTheMessagesAndTheNewMessagesCheck()
    {
        // Arrange
        var newMessagesCheck = new TaskCompletionSource();
        var orchestrator = new RecordingOrchestrator { DialogLoadingStart = newMessagesCheck.Task };
        var appState = new ScopedAppState { Dialogs = [CreateDialog("dialog-1")] };
        var component = new TestDialogLoadingComponent();
        component.SetDependencies(appState, orchestrator, "dialog-1");

        // Act
        var initialization = component.InitializeAsync();
        var whileLoading = component.IsCalculatingStatisticsValue;
        appState.Residency.MarkMessagesAssembled("dialog-1");
        var whileCheckingNewMessages = component.IsCalculatingStatisticsValue;
        newMessagesCheck.SetResult();
        await initialization;

        // Assert
        whileLoading.Should().BeFalse();
        whileCheckingNewMessages.Should().BeFalse();
        component.IsCalculatingStatisticsValue.Should().BeTrue();
    }

    [Fact]
    public async Task WhileTheMessengerAsksToWait_TheStageCountsTheSecondsDown_AndAfterItTheLoadingStageReturns()
    {
        // Arrange
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));
        var appState = new ScopedAppState { Dialogs = [CreateDialog("dialog-1")] };
        var component = new TestDialogLoadingComponent();
        component.SetDependencies(appState, new RecordingOrchestrator(), "dialog-1", clock);
        await component.InitializeAsync();

        // Act
        appState.Residency.BeginProviderWait("dialog-1", new ProviderWait("Lumen", clock.GetUtcNow() + TimeSpan.FromSeconds(75)));
        await component.RaiseSubscribedChangeAsync();
        var atTheStart = component.StageValue;
        clock.Advance(TimeSpan.FromSeconds(16));
        var later = component.StageValue;
        appState.Residency.EndProviderWait("dialog-1");
        await component.RaiseSubscribedChangeAsync();
        var after = component.StageValue;

        // Assert
        atTheStart.Should().Be("Lumen asked to wait — resuming in 1m 15s");
        later.Should().Be("Lumen asked to wait — resuming in 59s");
        after.Should().Be("Loading chat…");
    }

    [Fact]
    public async Task APauseInTheMiddleOfTheDownload_IsShownWithTheTimeLeftOfTheWholeLoad()
    {
        // Arrange
        const int chunks = 91;
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));
        var dialog = CreateDialog("dialog-1");
        dialog.MessagesCount = chunks * ProviderLimits.MessagePageSize;
        var appState = new ScopedAppState { Dialogs = [dialog] };
        appState.Services.DataProvider = new FakeDataProvider { Capabilities = ProviderCapabilities.RemoteHistory };
        var component = new TestDialogLoadingComponent();
        component.SetDependencies(appState, new RecordingOrchestrator(), "dialog-1", clock);
        await component.InitializeAsync();
        appState.Residency.TryClaimMessageChunks("dialog-1");
        appState.Residency.SetExpectedChunks("dialog-1", chunks, networkChunks: chunks);
        var atTheStart = component.StageValue;
        clock.Advance(TimeSpan.FromSeconds(10));
        for (int chunk = 0; chunk < 29; chunk++)
            appState.Residency.AppendMessageChunk("dialog-1", new MessageChunk([]));

        // Act
        appState.Residency.BeginProviderWait("dialog-1", new ProviderWait("Lumen", clock.GetUtcNow() + TimeSpan.FromSeconds(20)));
        await component.RaiseSubscribedChangeAsync();

        // Assert
        atTheStart.Should().Be("Loading chat…");
        component.StageValue.Should().Be("Lumen asked to wait — resuming in 20s · ~2m left");
    }

    [Fact]
    public async Task AFailedLoad_DropsThePauseItWasWaitingOut()
    {
        // Arrange
        var appState = new ScopedAppState { Dialogs = [CreateDialog("dialog-1")] };
        var component = new TestDialogLoadingComponent();
        component.SetDependencies(appState, new RecordingOrchestrator(), "dialog-1");
        appState.Residency.BeginProviderWait("dialog-1", new ProviderWait("Lumen", DateTimeOffset.MaxValue));

        // Act
        appState.Residency.RecordLoadFailure("dialog-1", "The chat could not be read.");

        // Assert
        appState.Residency.GetProviderWait("dialog-1").Should().BeNull();
        component.StageValue.Should().Be("Loading chat…");
    }

    private static DtoDialog CreateDialog(string id) => new()
    {
        Id = id,
        Recipient = new DtoUser
        {
            Id = $"{id}-user",
            FirstName = "Test",
        },
    };

    private sealed class TestDialogLoadingComponent : DialogLoadingComponent
    {
        public void SetDependencies(ScopedAppState appState, IWorkflowOrchestrator orchestrator, string dialogId, TimeProvider? clock = null)
        {
            AppState = appState;
            Orchestrator = orchestrator;
            DialogId = dialogId;
            Clock = clock ?? TimeProvider.System;
        }

        public bool Prerendering { get; set; }

        protected override bool IsPrerendering => Prerendering;

        public Task InitializeAsync() => OnParametersSetAsync();

        public Task MoveToAsync(string dialogId)
        {
            DialogId = dialogId;
            return OnParametersSetAsync();
        }

        public Task RaiseSubscribedChangeAsync() => OnSubscribedStateChangedAsync();

        public string StageValue => Stage;

        public string? PhotoSrcValue => PhotoSrc;

        public string? TitleValue => Title;

        public bool IsGroupValue => IsGroup;

        public bool IsCheckingForNewMessagesValue => IsCheckingForNewMessages;

        public bool ReadyForStatisticsValue => ReadyForStatistics;

        public bool IsCalculatingStatisticsValue => IsCalculatingStatistics;

        public DialogListLink ParentListValue => ParentList;

        public string? NotInListHeadingValue => NotInListHeading;

        public string FailureHeadingValue => FailureHeading;

        public string? FailureReasonValue => FailureReason;

        public Task ClickTryAgainAsync() => RetryAsync();

        public IReadOnlyList<DialogListLink> ListsToLookInValue => ListsToLookIn;
    }
}
