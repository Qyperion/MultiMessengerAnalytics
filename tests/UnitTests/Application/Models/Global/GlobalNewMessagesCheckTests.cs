using AwesomeAssertions;

using Microsoft.AspNetCore.Components;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalNewMessagesCheckTests
{
    private static readonly DateTime ListBefore = new(2026, 11, 14, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ListAfter = new(2026, 11, 15, 18, 0, 0, DateTimeKind.Utc);

    private static readonly GlobalRunPlan AllUpToDate = new() { SkipCount = 152 };

    [Fact]
    public void Check_BeforeItRuns_SaysNothing()
    {
        // Arrange
        var check = new GlobalNewMessagesCheck();

        // Act & Assert
        check.State.Should().Be(NewMessagesCheckState.NotChecked);
        check.IsChecking.Should().BeFalse();
        GlobalRunLabels.NewMessagesCheckNote(check.State, AllUpToDate).Should().BeNull();
    }

    [Fact]
    public void Check_WhileTheChatListIsRefreshed_IsChecking()
    {
        // Arrange
        var check = new GlobalNewMessagesCheck();

        // Act
        check.Begin(ListBefore);

        // Assert
        check.IsChecking.Should().BeTrue();
        GlobalRunLabels.NewMessagesCheckNote(check.State, AllUpToDate).Should().Be("Refreshing the chat list…");
    }

    [Fact]
    public void Check_AfterARefreshThatBringsNothing_SaysEveryChatIsUpToDate()
    {
        // Arrange
        var check = new GlobalNewMessagesCheck();
        check.Begin(ListBefore);

        // Act
        check.Complete(ListAfter, AllUpToDate);

        // Assert
        check.State.Should().Be(NewMessagesCheckState.UpToDate);
        GlobalRunLabels.NewMessagesCheckNote(check.State, AllUpToDate)
            .Should().Be("No new messages: every selected chat is up to date.");
    }

    [Theory]
    [InlineData(1, 0, "1 chat has new messages.")]
    [InlineData(3, 0, "3 chats have new messages.")]
    [InlineData(2, 1, "3 chats have new messages.")]
    public void Check_AfterARefreshThatBringsNewMessages_CountsTheirChats_AndOffersTheRun(int refresh, int download, string expected)
    {
        // Arrange
        var plan = new GlobalRunPlan { RefreshCount = refresh, DownloadCount = download, SkipCount = 150 };
        var check = new GlobalNewMessagesCheck();
        check.Begin(ListBefore);

        // Act
        check.Complete(ListAfter, plan);

        // Assert
        check.State.Should().Be(NewMessagesCheckState.FoundNewMessages);
        GlobalRunLabels.NewMessagesCheckNote(check.State, plan).Should().Be(expected);
        GlobalRunLabels.StartButton(plan, listCanChange: true).Should().Be("Start summarizing");
    }

    [Fact]
    public void Check_RefusedWhileTheChatListIsStillRead_SaysSo_NotThatAllIsUpToDate()
    {
        // Arrange
        var check = new GlobalNewMessagesCheck();
        check.Begin(ListBefore);

        // Act
        check.Refuse();
        check.Complete(ListAfter, AllUpToDate);

        // Assert
        check.State.Should().Be(NewMessagesCheckState.Refused);
        GlobalRunLabels.NewMessagesCheckNote(check.State, AllUpToDate)
            .Should().Be("The chat list is still being read. Try again in a moment.");
    }

    [Theory]
    [MemberData(nameof(ListsOfAFailedRefresh))]
    public void Check_AfterARefreshThatLeftTheOldList_SaysNothingWasChecked(DateTime? before, DateTime? after)
    {
        // Arrange
        var check = new GlobalNewMessagesCheck();
        check.Begin(before);

        // Act
        check.Complete(after, AllUpToDate);

        // Assert
        check.State.Should().Be(NewMessagesCheckState.Failed);
        GlobalRunLabels.NewMessagesCheckNote(check.State, AllUpToDate)
            .Should().Be("The chat list could not be refreshed, so nothing was checked.");
    }

    public static TheoryData<DateTime?, DateTime?> ListsOfAFailedRefresh => new()
    {
        { ListBefore, ListBefore },
        { null, null },
    };

    [Fact]
    public void Check_Reset_DropsAVerdict_ButNeverACheckInFlight()
    {
        // Arrange
        var finished = new GlobalNewMessagesCheck();
        finished.Begin(ListBefore);
        finished.Complete(ListAfter, AllUpToDate);
        var inFlight = new GlobalNewMessagesCheck();
        inFlight.Begin(ListBefore);

        // Act
        finished.Reset();
        inFlight.Reset();

        // Assert
        finished.State.Should().Be(NewMessagesCheckState.NotChecked);
        inFlight.IsChecking.Should().BeTrue();
    }

    [Fact]
    public async Task Picker_WithEveryChatUpToDate_RefreshesTheChatList_InsteadOfStartingARun()
    {
        // Arrange
        var orchestrator = new RecordingOrchestrator();
        var picker = await Picker.WithOneUpToDateGroupAsync(orchestrator);

        // Act
        await picker.ClickStartAsync();

        // Assert
        orchestrator.RefreshConversationsCalls.Should().Be(1);
        picker.StartedRuns.Should().BeEmpty();
        picker.IsChecking.Should().BeTrue();
    }

    [Fact]
    public async Task Picker_AfterARefreshWithNewMessages_OffersTheRun_AndStartsItOnlyOnTheNextClick()
    {
        // Arrange
        var picker = await Picker.WithOneUpToDateGroupAsync(new RecordingOrchestrator());
        await picker.ClickStartAsync();

        // Act
        picker.EndRefresh(ListAfter, lastMessageId: "newer");
        var noteAfterRefresh = picker.Note;
        var labelAfterRefresh = picker.Label;
        var runsAfterRefresh = picker.StartedRuns.Count;
        await picker.ClickStartAsync();

        // Assert
        noteAfterRefresh.Should().Be("1 chat has new messages.");
        labelAfterRefresh.Should().Be("Start summarizing");
        runsAfterRefresh.Should().Be(0);
        picker.StartedRuns.Should().ContainSingle().Which.Should().ContainSingle(selection => selection.Id.Id == Picker.GroupId);
    }

    [Fact]
    public async Task Picker_AfterARefreshWithoutNewMessages_SaysSo_AndKeepsOfferingTheCheck()
    {
        // Arrange
        var picker = await Picker.WithOneUpToDateGroupAsync(new RecordingOrchestrator());
        await picker.ClickStartAsync();

        // Act
        picker.EndRefresh(ListAfter, lastMessageId: Picker.SummarizedLastMessageId);

        // Assert
        picker.IsChecking.Should().BeFalse();
        picker.Note.Should().Be("No new messages: every selected chat is up to date.");
        picker.Label.Should().Be("Check for new messages");
    }

    [Fact]
    public async Task Picker_WhoseRefreshIsRefused_SaysSo_AndStaysUnlocked()
    {
        // Arrange
        var picker = await Picker.WithOneUpToDateGroupAsync(new RecordingOrchestrator { RefusesRefresh = true });

        // Act
        await picker.ClickStartAsync();

        // Assert
        picker.IsChecking.Should().BeFalse();
        picker.Note.Should().Be("The chat list is still being read. Try again in a moment.");
        picker.StartedRuns.Should().BeEmpty();
    }

    [Fact]
    public async Task Picker_WhoseRefreshIsStillRunning_KeepsChecking()
    {
        // Arrange
        var picker = await Picker.WithOneUpToDateGroupAsync(new RecordingOrchestrator());
        await picker.ClickStartAsync();

        // Act
        picker.TickWhileRefreshing();

        // Assert
        picker.IsChecking.Should().BeTrue();
        picker.Note.Should().Be("Refreshing the chat list…");
    }

    private sealed class Picker : GlobalChatPickerComponent
    {
        public const string GroupId = "g1";
        public const string SummarizedLastMessageId = "last";

        public List<IReadOnlyList<GlobalChatSelection>> StartedRuns { get; } = [];

        public static async Task<Picker> WithOneUpToDateGroupAsync(RecordingOrchestrator orchestrator)
        {
            var cache = new FakeCacheService();
            var appState = new ScopedAppState
            {
                Chats = [Group(SummarizedLastMessageId)],
                ConversationsFetchedAtUtc = ListBefore,
            };
            appState.Services.CacheService = cache;

            var summaryStore = new GlobalSummaryStore(() => cache);
            var basis = SummaryBasis.Of(appState.StatisticsSettings.ToConfiguration(), appState.ZoneTimeline.Key);
            var summary = Summaries.Chat(GroupId, kind: DialogKind.Group) with
            {
                SettingsHash = basis.SettingsHash,
                ZonesKey = basis.ZonesKey,
            };
            await summaryStore.Upsert(summary, ListBefore, TestContext.Current.CancellationToken);

            var picker = new Picker
            {
                AppState = appState,
                SummaryStore = summaryStore,
                SelectionStore = new EmptySelectionStore(),
                Orchestrator = orchestrator,
            };
            // The receiver is not the picker: a component receiver re-renders, and nothing renders it here.
            picker.OnStart = EventCallback.Factory.Create<IReadOnlyList<GlobalChatSelection>>(picker.StartedRuns, picker.StartedRuns.Add);
            await picker.OnInitializedAsync();
            return picker;
        }

        protected override bool IsPrerendering => false;

        public bool IsChecking => IsCheckingForNewMessages;
        public string? Note => NewMessagesCheckNote;
        public string Label => StartLabel;

        public async Task ClickStartAsync()
        {
            await StartAsync();
            // The orchestrator double starts nothing; the real one raises the flag that only the refresh's end lowers.
            if (IsChecking)
                AppState.IsRefreshingConversations = true;
        }

        public void TickWhileRefreshing() => ApplyChatList();

        public void EndRefresh(DateTime fetchedAtUtc, string lastMessageId)
        {
            AppState.Chats = [Group(lastMessageId)];
            AppState.ConversationsFetchedAtUtc = fetchedAtUtc;
            AppState.IsRefreshingConversations = false;
            ApplyChatList();
        }

        private static DtoChat Group(string lastMessageId) =>
            new() { Id = GroupId, Title = "Group", MessagesCount = 10, LastMessageId = lastMessageId };
    }

    private sealed class EmptySelectionStore : IGlobalChatSelectionStore
    {
        public Task<IReadOnlyList<GlobalSelectionOverride>> Get(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<GlobalSelectionOverride>>([]);

        public Task Save(IReadOnlyList<GlobalSelectionOverride> overrides, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
