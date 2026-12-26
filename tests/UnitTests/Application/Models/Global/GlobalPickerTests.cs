using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Infrastructure.Auth.Jwt;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;
using System.Security.Claims;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalPickerTests
{
    [Fact]
    public void MembersColumn_ShowsOnlyForAProviderWithAMemberList()
    {
        // Arrange
        var withList = PickerView.Telling(ProviderData.Roster);
        var withoutList = PickerView.Telling(ProviderData.Calls);

        // Act & Assert
        withList.MembersShown.Should().BeTrue();
        withoutList.MembersShown.Should().BeFalse();
    }

    [Fact]
    public void DefaultInclusion_ExcludesBotsTheServiceDialogAndSavedMessages_IncludesEverythingElse()
    {
        // Act & Assert
        Row("normal").DefaultIncluded.Should().BeTrue();
        Row("bot", isBot: true).DefaultIncluded.Should().BeFalse();
        Row("service", isService: true).DefaultIncluded.Should().BeFalse();
        Row("self", isSavedMessages: true).DefaultIncluded.Should().BeFalse();
    }

    [Fact]
    public void ConversationWithPerson_ExcludesBotsTheServiceDialogAndSavedMessages_WhateverTheBotSetting()
    {
        // Act & Assert
        Row("normal", excludeBots: false).IsConversationWithPerson.Should().BeTrue();
        Row("bot", isBot: true, excludeBots: false).IsConversationWithPerson.Should().BeFalse();
        Row("service", isService: true).IsConversationWithPerson.Should().BeFalse();
        Row("self", isSavedMessages: true).IsConversationWithPerson.Should().BeFalse();
    }

    [Fact]
    public void UntouchedRow_FollowsItsDefault()
    {
        // Arrange & Act
        var selection = new GlobalChatSelectionState();

        // Assert
        selection.IsSelected(Row("normal")).Should().BeTrue();
        selection.IsSelected(Row("bot", isBot: true)).Should().BeFalse();
    }

    [Fact]
    public void DefaultInclusion_WithBotsAllowed_IncludesBots_ButStillExcludesServiceDialogAndSavedMessages()
    {
        // Act & Assert
        Row("bot", isBot: true, excludeBots: false).DefaultIncluded.Should().BeTrue();
        Row("service", isService: true, excludeBots: false).DefaultIncluded.Should().BeFalse();
        Row("self", isSavedMessages: true, excludeBots: false).DefaultIncluded.Should().BeFalse();
    }

    [Fact]
    public void SavedMessages_CanStillBeCheckedByHand()
    {
        // Arrange
        var selection = new GlobalChatSelectionState();
        var savedMessages = Row("self", isSavedMessages: true);

        // Act
        selection.Set(savedMessages, true);

        // Assert
        selection.IsSelected(savedMessages).Should().BeTrue();
    }

    [Fact]
    public void ExcludeBotsFlippedOff_RedefaultsUntouchedBotToIncluded()
    {
        // Arrange & Act
        var selection = new GlobalChatSelectionState();

        // Assert
        selection.IsSelected(Row("bot", isBot: true, excludeBots: true)).Should().BeFalse();
        selection.IsSelected(Row("bot", isBot: true, excludeBots: false)).Should().BeTrue();
    }

    [Fact]
    public void ExcludeBotsFlip_PreservesExplicitSelection()
    {
        // Arrange & Act
        var selection = new GlobalChatSelectionState();

        // Assert
        selection.Set(Row("bot", isBot: true, excludeBots: true), included: true);

        selection.IsSelected(Row("bot", isBot: true, excludeBots: false)).Should().BeTrue();
    }

    [Fact]
    public void Set_BackToDefault_DropsTheOverride()
    {
        // Arrange
        var selection = new GlobalChatSelectionState();
        var normal = Row("normal");

        // Act
        selection.Set(normal, included: false);

        // Assert
        selection.ToOverrides().Should().ContainSingle();

        selection.Set(normal, included: true);
        selection.ToOverrides().Should().BeEmpty("an explicit choice matching the default is not a deviation");
    }

    [Fact]
    public void Overrides_PersistDeviationsOnly_AndRoundTripThroughStorage()
    {
        // Arrange
        var bot = Row("bot", isBot: true);
        var normal = Row("normal");
        var group = Row("group", kind: ConversationKind.Group);

        var selection = new GlobalChatSelectionState();

        // Act
        selection.Set(bot, included: true);        // re-include a bot (deviation)
        selection.Set(normal, included: false);    // exclude a normal chat (deviation)
        selection.Set(group, included: true);      // matches default → not stored

        var overrides = selection.ToOverrides();

        // Assert
        overrides.Should().HaveCount(2);

        var restored = GlobalChatSelectionState.FromOverrides(overrides);
        restored.IsSelected(bot).Should().BeTrue();
        restored.IsSelected(normal).Should().BeFalse();
        restored.IsSelected(group).Should().BeTrue();
    }

    [Fact]
    public void Overrides_MapKindAcrossTheStorageBoundary()
    {
        // Arrange
        var selection = new GlobalChatSelectionState();
        selection.Set(Row("dialog", isBot: true), included: true);
        selection.Set(Row("group", kind: ConversationKind.Group), included: false);

        // Act
        var overrides = selection.ToOverrides();

        // Assert
        overrides.Should().ContainSingle(o => o.DialogId == "dialog" && o.Kind == DialogKind.Private && o.Included);
        overrides.Should().ContainSingle(o => o.DialogId == "group" && o.Kind == DialogKind.Group && !o.Included);
    }

    [Fact]
    public void SetMany_TogglesEveryRow_AndAllSelectedTracksIt()
    {
        // Arrange
        var rows = new List<GlobalChatPickerRow> { Row("a"), Row("b", isBot: true), Row("c") };
        var selection = new GlobalChatSelectionState();

        // Act
        selection.SetMany(rows, included: true);

        // Assert
        selection.AllSelected(rows).Should().BeTrue();
        selection.SelectedCount(rows).Should().Be(3);

        selection.SetMany(rows, included: false);
        selection.AllSelected(rows).Should().BeFalse();
        selection.SelectedCount(rows).Should().Be(0);
    }

    [Fact]
    public void IncludeBotsPreset_AddsTheBotsToThePeople_ButNeitherTheServiceDialogNorSavedMessages()
    {
        // Arrange
        var rows = PresetRows();
        var selection = new GlobalChatSelectionState();

        // Act
        GlobalPrivatePresets.Apply(selection, rows, GlobalPrivatePresets.IncludeBots);

        // Assert
        rows.Where(selection.IsSelected).Select(row => row.DialogId).Should().Equal("person", "bot");
        GlobalPrivatePresets.Of(selection, rows).Should().Be(GlobalPrivatePresets.IncludeBots);
    }

    [Fact]
    public void OnlyHumanChatsPreset_TakesThePeopleAlone_AfterIncludeBots()
    {
        // Arrange
        var rows = PresetRows();
        var selection = new GlobalChatSelectionState();
        GlobalPrivatePresets.Apply(selection, rows, GlobalPrivatePresets.IncludeBots);

        // Act
        GlobalPrivatePresets.Apply(selection, rows, GlobalPrivatePresets.OnlyHumanChats);

        // Assert
        rows.Where(selection.IsSelected).Select(row => row.DialogId).Should().Equal("person");
        GlobalPrivatePresets.Of(selection, rows).Should().Be(GlobalPrivatePresets.OnlyHumanChats);
    }

    [Fact]
    public void PrivatePreset_OfAHandTunedSelection_IsNeither()
    {
        // Arrange
        var rows = PresetRows();
        var everything = new GlobalChatSelectionState();
        everything.SetMany(rows, included: true);
        var withoutThePerson = new GlobalChatSelectionState();
        GlobalPrivatePresets.Apply(withoutThePerson, rows, GlobalPrivatePresets.IncludeBots);
        withoutThePerson.Set(rows[0], included: false);

        // Act & Assert
        GlobalPrivatePresets.Of(everything, rows).Should().BeNull("Saved Messages and the service dialog were ticked by hand");
        GlobalPrivatePresets.Of(withoutThePerson, rows).Should().BeNull();
    }

    [Fact]
    public void PrivatePreset_WithoutBots_ReadsAsOnlyHumanChats()
    {
        // Arrange
        IReadOnlyList<GlobalChatPickerRow> rows = [Row("person"), Row("self", isSavedMessages: true)];
        var selection = new GlobalChatSelectionState();

        // Act & Assert
        GlobalPrivatePresets.Of(selection, rows).Should().Be(GlobalPrivatePresets.OnlyHumanChats);
    }

    [Fact]
    public void ToSelections_YieldsKindQualifiedIncludedRows_InOrder()
    {
        // Arrange
        var rows = new List<GlobalChatPickerRow>
        {
            Row("a"),
            Row("bot", isBot: true),
            Row("group", kind: ConversationKind.Group),
        };
        var selection = new GlobalChatSelectionState();

        // Act
        var selections = selection.ToSelections(rows);

        // Assert
        selections.Select(s => s.Id.Id).Should().Equal("a", "group");
        selections.Should().ContainSingle(s => s.Id.Id == "group" && s.Kind == ConversationKind.Group);
    }

    [Fact]
    public void PickerRow_ShowsThePeoplesMessages_ButReadsEveryRow()
    {
        // Arrange
        var group = new DtoChat { Id = "g", Title = "Hike", MessagesCount = 120, ServiceMessagesCount = 20 };

        // Act
        var row = GlobalChatPickerRow.Of(group, excludeBots: true, GlobalSummaryState.None, cachedMessagesCount: 0);

        // Assert
        row.PeopleMessagesCount.Should().Be(100);
        row.MessagesToDownload.Should().Be(120);
    }

    [Fact]
    public void Estimate_SplitsCachedFromToDownload_AndEstimatesDuration()
    {
        // Arrange
        var rows = new List<GlobalChatPickerRow>
        {
            Row("a", scouted: 150, cached: 0),
            Row("b", scouted: 200, cached: 200), // fully cached → nothing to download
            Row("c", scouted: 50, cached: 20),
        };

        // Act
        var estimate = GlobalDownloadEstimate.For(rows, Downloads);

        // Assert
        estimate.MessagesToDownload.Should().Be(180);   // 150 + 0 + 30
        estimate.AlreadyCoveredMessages.Should().Be(220);
        // Each chat in 100-message requests: 2 + 0 + 1.
        estimate.EstimatedDuration.Should().Be(3 * GlobalDownloadEstimate.TimePerRequest);
    }

    [Fact]
    public void Estimate_CountsARequestForEveryChatWithAnythingToDownload()
    {
        // Arrange
        var rows = Enumerable.Range(0, 150).Select(index => Row($"{index}", scouted: 1)).ToList();

        // Act
        var estimate = GlobalDownloadEstimate.For(rows, Downloads);

        // Assert
        estimate.MessagesToDownload.Should().Be(150);
        estimate.EstimatedDuration.Should().Be(150 * GlobalDownloadEstimate.TimePerRequest,
            "150 one-message chats are 150 requests, not the 2 their messages would fill");
    }

    [Fact]
    public void Estimate_OfTheMeasuredRunsRequests_ReadsAsARangeAroundItsTime()
    {
        // Arrange — the 1 825 history requests of the run that took 23 min 10 s.
        var rows = Enumerable.Range(0, 18).Select(index => Row($"big {index}", scouted: 10_000))
            .Concat(Enumerable.Range(0, 25).Select(index => Row($"small {index}", scouted: 1)))
            .ToList();

        // Act
        var estimate = GlobalDownloadEstimate.For(rows, Downloads);

        // Assert
        estimate.EstimatedDuration.Should().Be(1_825 * GlobalDownloadEstimate.TimePerRequest);
        estimate.EstimatedDuration.Should().BeCloseTo(new TimeSpan(0, 23, 10), TimeSpan.FromSeconds(10));
        estimate.EstimatedDuration.FormatEstimateRange().Should().Be("20–25 min");
    }

    [Fact]
    public void Estimate_OfADownloadingSession_CountsAsCoveredOnlyTheCachedMessages_OfFreshSummariesToo()
    {
        // Arrange — a fresh summary keeps no messages: opening its chat downloads it again.
        var rows = new List<GlobalChatPickerRow>
        {
            Row("fresh", scouted: 300, cached: 0, state: GlobalSummaryState.Fresh),
            Row("fresh and cached", scouted: 80, cached: 80, state: GlobalSummaryState.Fresh),
            Row("stale", scouted: 100, cached: 40, state: GlobalSummaryState.Stale),
        };

        // Act
        var estimate = GlobalDownloadEstimate.For(rows, Downloads);

        // Assert
        estimate.MessagesToDownload.Should().Be(60);
        estimate.AlreadyCoveredMessages.Should().Be(80 + 40);
    }

    [Fact]
    public void Estimate_OfADownloadingSession_CountsNoMoreCachedMessagesThanTheColumnShows()
    {
        // Arrange — the cache holds the chat's service lines, which the people's column leaves out.
        var rows = new List<GlobalChatPickerRow>
        {
            Row("group", kind: ConversationKind.Group, scouted: 120, people: 100, cached: 120),
        };

        // Act
        var estimate = GlobalDownloadEstimate.For(rows, Downloads);

        // Assert
        estimate.AlreadyCoveredMessages.Should().Be(100);
        estimate.MessagesToDownload.Should().Be(0);
    }

    [Fact]
    public void Estimate_OfAnImport_CountsThePeoplesMessagesOfTheColumn_ButTheTimeByEveryRow()
    {
        // Arrange — an import's list tells its member events apart and keeps no messages in the cache.
        var rows = new List<GlobalChatPickerRow>
        {
            Row("private", scouted: 396, people: 396),
            Row("group", kind: ConversationKind.Group, scouted: 231, people: 228),
            Row("summarized", scouted: 130, people: 129, state: GlobalSummaryState.Fresh),
        };

        // Act
        var estimate = GlobalDownloadEstimate.For(rows, Reads);

        // Assert
        estimate.MessagesToDownload.Should().Be(396 + 228);
        estimate.AlreadyCoveredMessages.Should().Be(129);
        estimate.EstimatedDuration.Should().Be((4 + 3) * GlobalDownloadEstimate.TimePerRequest,
            "the member events are read too");
    }

    [Fact]
    public void Estimate_OfALiveSession_CountsTheMessengersOwnCountLessTheCachedMessages()
    {
        // Arrange — a live messenger's count holds its service lines, so the column shows it as it is.
        var rows = new List<GlobalChatPickerRow>
        {
            Row("partly cached", scouted: 150, cached: 120),
            Row("new", kind: ConversationKind.Group, scouted: 40),
        };

        // Act
        var estimate = GlobalDownloadEstimate.For(rows, Downloads);

        // Assert
        estimate.MessagesToDownload.Should().Be(30 + 40);
        estimate.AlreadyCoveredMessages.Should().Be(120);
    }

    [Fact]
    public void Estimate_WithEverythingCached_HasZeroDownloadAndDuration()
    {
        // Arrange
        var rows = new List<GlobalChatPickerRow> { Row("a", scouted: 100, cached: 100) };

        // Act
        var estimate = GlobalDownloadEstimate.For(rows, Downloads);

        // Assert
        estimate.MessagesToDownload.Should().Be(0);
        estimate.EstimatedDuration.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void CachedMessages_ReadsTheRecordedCount_SoNewMessagesBeyondItStayVisible()
    {
        // Arrange — a full chunk and a 3-message tail; the chat has 7 new messages since.
        var recorded = new CachedMessagesManifest { ChunkCount = 2, MessageCount = 103 };

        // Act & Assert
        GlobalDownloadVolume.CachedMessages(recorded, scoutedCount: 110).Should().Be(103);
    }

    [Fact]
    public void RunPlan_SplitsSelectionIntoDownloadRefreshSkip()
    {
        // Arrange
        var rows = new List<GlobalChatPickerRow>
        {
            Row("new", scouted: 150, cached: 0),
            Row("stale", scouted: 100, cached: 40, state: GlobalSummaryState.Stale),
            Row("fresh", scouted: 300, cached: 0, state: GlobalSummaryState.Fresh),
        };

        // Act
        var plan = GlobalRunPlan.For(rows);

        // Assert
        plan.DownloadCount.Should().Be(1);
        plan.RefreshCount.Should().Be(1);
        plan.SkipCount.Should().Be(1);
        plan.HasWork.Should().BeTrue();
    }

    [Fact]
    public void RunPlan_AllFresh_HasNoWork()
    {
        // Arrange
        var rows = new List<GlobalChatPickerRow>
        {
            Row("a", scouted: 100, state: GlobalSummaryState.Fresh),
            Row("b", scouted: 200, state: GlobalSummaryState.Fresh),
        };

        // Act
        var plan = GlobalRunPlan.For(rows);

        // Assert
        plan.HasWork.Should().BeFalse();
        plan.SkipCount.Should().Be(2);
    }

    [Fact]
    public void RunPlan_OfAChatARunFoundEmpty_SkipsIt_WithNothingToRead()
    {
        // Arrange
        var rows = new List<GlobalChatPickerRow>
        {
            Row("pins-only", scouted: 3, people: 0, state: GlobalSummaryState.Empty),
            Row("fresh", scouted: 200, state: GlobalSummaryState.Fresh),
        };

        // Act
        var plan = GlobalRunPlan.For(rows);

        // Assert
        plan.HasWork.Should().BeFalse();
        plan.SkipCount.Should().Be(2);
        rows[0].MessagesToDownload.Should().Be(0);
        rows[0].PeopleMessagesToRead.Should().Be(0);
    }

    [Fact]
    public void RunPlan_EmptySelection_HasNoWork()
    {
        // Act & Assert
        GlobalRunPlan.For([]).HasWork.Should().BeFalse();
    }

    [Theory]
    [InlineData(0, 0, 152, "Check for new messages")]
    [InlineData(0, 1, 151, "Start summarizing")]
    [InlineData(3, 0, 0, "Start summarizing")]
    [InlineData(0, 0, 0, "Start summarizing")]
    public void StartButton_OnlyChecksForNewMessagesWhenEveryChosenChatIsUpToDate(int download, int refresh, int skip, string expected)
    {
        // Arrange
        var plan = new GlobalRunPlan { DownloadCount = download, RefreshCount = refresh, SkipCount = skip };

        // Act & Assert
        GlobalRunLabels.StartButton(plan, listCanChange: true).Should().Be(expected);
    }

    [Fact]
    public void StartButton_WithAListThatCannotChange_NeverOffersToCheckForNewMessages()
    {
        // Arrange
        var plan = new GlobalRunPlan { SkipCount = 152 };

        // Act & Assert
        GlobalRunLabels.OnlyChecksForNewMessages(plan, listCanChange: false).Should().BeFalse();
        GlobalRunLabels.StartButton(plan, listCanChange: false).Should().Be("Start summarizing");
    }

    [Theory]
    [InlineData(GlobalChatStage.Downloading, true, "Downloading messages, then summarizing")]
    [InlineData(GlobalChatStage.DownloadingNew, true, "Downloading new messages, then summarizing")]
    [InlineData(GlobalChatStage.Downloading, false, "Reading messages, then summarizing")]
    [InlineData(GlobalChatStage.LoadingCache, false, "Reading messages, then summarizing")]
    [InlineData(GlobalChatStage.DownloadingNew, false, "Reading new messages, then summarizing")]
    [InlineData(GlobalChatStage.Summarizing, false, "Summarizing…")]
    public void StageLabel_SpeaksOfDownloadingOnlyWhenMessagesComeOverTheNetwork(GlobalChatStage stage, bool downloads, string expected)
    {
        // Act & Assert
        GlobalRunLabels.StageLabel(stage, downloads).Should().Be(expected);
    }

    [Theory]
    [InlineData(GlobalSummaryState.Fresh, true, "Up to date")]
    [InlineData(GlobalSummaryState.Stale, false, "Needs refresh")]
    [InlineData(GlobalSummaryState.Empty, false, "Empty")]
    [InlineData(GlobalSummaryState.None, false, "Not summarized")]
    public void SummaryColumn_MarksOnlyACurrentSummaryWithACheck_AndLabelsTheStatesThatAskForARun(
        GlobalSummaryState state, bool check, string label)
    {
        // Act & Assert
        PickerSection.ShowsCheck(state).Should().Be(check);
        PickerSection.Label(state).Should().Be(label);
    }

    // 22:30 UTC is already the next calendar day for a UTC+3 user.
    [Fact]
    public void LastMessageDate_IsLabelledWithTheUserZoneCalendarDate()
    {
        // Arrange
        var picker = PickerSection.ForUserAt(TimeSpan.FromHours(3));
        var lateEveningUtc = new DateTime(2026, 3, 1, 22, 30, 0, DateTimeKind.Utc);

        // Act
        var label = picker.LastMessageDateLabel(lateEveningUtc);

        // Assert
        label.Should().Be(new DateTime(2026, 3, 2).ToString("d", CultureInfo.CurrentCulture));
    }

    [Fact]
    public void LastMessageDate_WestOfUtc_IsLabelledWithThePreviousCalendarDate()
    {
        // Arrange
        var picker = PickerSection.ForUserAt(TimeSpan.FromHours(-5));
        var earlyMorningUtc = new DateTime(2026, 3, 2, 1, 30, 0, DateTimeKind.Utc);

        // Act
        var label = picker.LastMessageDateLabel(earlyMorningUtc);

        // Assert
        label.Should().Be(new DateTime(2026, 3, 1).ToString("d", CultureInfo.CurrentCulture));
    }

    [Fact]
    public void LastMessageDate_NotScoutedYet_HasNoLabel()
    {
        // Act & Assert
        PickerSection.ForUserAt(TimeSpan.FromHours(3)).LastMessageDateLabel(null).Should().BeNull();
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public void ACountStillMissing_IsCountedOnlyWhileAScoutOrARefreshRuns(bool isGroupScouting, bool isRefreshing, bool counting)
    {
        // Arrange
        var picker = PickerSection.ForUserAt(TimeSpan.Zero);
        picker.State.IsGroupScouting = isGroupScouting;
        picker.State.IsRefreshingConversations = isRefreshing;

        // Act & Assert
        picker.Counting.Should().Be(counting);
    }

    [Fact]
    public void FinishedRun_OpensTheStatisticsOnItsOwn_OnlyAfterACleanFinishAndWhenAsked()
    {
        // Arrange
        var clean = FinishedRun(GlobalChatResult.Summarized, GlobalChatResult.Skipped, GlobalChatResult.Empty);
        var withFailure = FinishedRun(GlobalChatResult.Summarized, GlobalChatResult.Failed);
        var stopped = FinishedRun(GlobalChatResult.Summarized);
        stopped.Finish(cancelled: true);
        var running = GlobalRuns.Of(10);

        // Act & Assert
        LoadingPage.OpensStatistics(clean, openWhenDone: true).Should().BeTrue();
        LoadingPage.OpensStatistics(clean, openWhenDone: false).Should().BeFalse();
        LoadingPage.OpensStatistics(withFailure, openWhenDone: true).Should().BeFalse();
        LoadingPage.OpensStatistics(stopped, openWhenDone: true).Should().BeFalse();
        LoadingPage.OpensStatistics(running, openWhenDone: true).Should().BeFalse();
    }

    private static GlobalLoadingProgress FinishedRun(params GlobalChatResult[] results)
    {
        var run = GlobalRuns.Of([.. results.Select(_ => 10)]);
        for (var index = 0; index < results.Length; index++)
            run.CompleteChat(index, new GlobalChatOutcome { Id = $"{index}", Name = $"{index}", Result = results[index] });

        run.Finish(cancelled: false);
        return run;
    }

    private static readonly GlobalRunWording Downloads = new(Downloads: true);
    private static readonly GlobalRunWording Reads = new(Downloads: false);

    private static GlobalChatPickerRow Row(
        string id,
        ConversationKind kind = ConversationKind.Private,
        bool isBot = false,
        bool isService = false,
        bool isSavedMessages = false,
        bool excludeBots = true,
        int? scouted = null,
        int cached = 0,
        GlobalSummaryState state = GlobalSummaryState.None,
        int? people = null) => new()
        {
            Kind = kind,
            Id = id,
            Name = id,
            ScoutedMessagesCount = scouted,
            PeopleMessagesCount = people ?? scouted,
            IsBot = isBot,
            IsServiceDialog = isService,
            IsSavedMessages = isSavedMessages,
            ExcludeBots = excludeBots,
            CachedMessagesCount = cached,
            SummaryState = state,
        };

    private static IReadOnlyList<GlobalChatPickerRow> PresetRows() =>
    [
        Row("person"),
        Row("bot", isBot: true),
        Row("service", isService: true),
        Row("self", isSavedMessages: true),
    ];

    private sealed class PickerSection : GlobalPickerSectionComponent
    {
        public static PickerSection ForUserAt(TimeSpan utcOffset)
        {
            var timeZone = TestTimeZones.WholeHours((int)utcOffset.TotalHours);
            var identity = new ClaimsIdentity(
                [new Claim(CustomClaimTypes.Timezone, TimeZoneClaim.ValueOf(timeZone))],
                JwtAuthenticationOptions.AuthenticationScheme);

            return new PickerSection { AppState = new ScopedAppState { UserPrincipal = new UserPrincipal(identity) } };
        }

        public ScopedAppState State => AppState;

        public bool Counting => IsCounting;

        public string? LastMessageDateLabel(DateTime? utc) => AppState.ListDay(utc);

        public static bool ShowsCheck(GlobalSummaryState state) => ShowsAsCheck(state);

        public static string Label(GlobalSummaryState state) => SummaryStateLabel(state);
    }

    private sealed class PickerView : GlobalChatPickerComponent
    {
        public static PickerView Telling(ProviderData data)
        {
            var view = new PickerView { AppState = new ScopedAppState() };
            view.AppState.Services.DataProvider = new FakeDataProvider { Data = data };
            return view;
        }

        public bool MembersShown => ShowsMembers;
    }

    private sealed class LoadingPage : GlobalLoadingComponent
    {
        public static bool OpensStatistics(GlobalLoadingProgress run, bool openWhenDone) =>
            OpensStatisticsWhenDone(run, openWhenDone);
    }
}
