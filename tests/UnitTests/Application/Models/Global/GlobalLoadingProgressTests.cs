using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class GlobalLoadingProgressTests
{
    [Fact]
    public void Progress_FoldsCurrentChunkFractionIntoTheOverallBar()
    {
        // Arrange & Act
        var progress = GlobalRuns.Of(100, 100);

        // Assert
        progress.OverallPercent.Should().Be(0);

        progress.BeginChat(0);
        progress.UpdateChunkProgress(loadedChunks: 1, expectedChunks: 2);

        progress.CurrentChatPercent.Should().Be(50);
        // Half of the first chat's weight (50) out of 200 total.
        progress.OverallPercent.Should().Be(25);
    }

    [Fact]
    public void Progress_AdvancesAndTalliesOutcomes_OnCompletion()
    {
        // Arrange
        var progress = GlobalRuns.Of(100, 100);

        progress.BeginChat(0);

        // Act
        progress.CompleteChat(0, Outcome(GlobalChatResult.Summarized));

        // Assert
        progress.DoneChats.Should().Be(1);
        progress.SummarizedCount.Should().Be(1);
        progress.OverallPercent.Should().Be(50);

        progress.BeginChat(1);
        progress.CompleteChat(1, Outcome(GlobalChatResult.Failed));

        progress.FailedCount.Should().Be(1);
        progress.HasFailures.Should().BeTrue();
        progress.OverallPercent.Should().Be(100);
    }

    [Fact]
    public void Progress_ChatFailingBeforeItBegins_StillCompletesItsWeight()
    {
        // Arrange
        var progress = GlobalRuns.Of(100, 300);

        // Act
        progress.CompleteChat(0, Outcome(GlobalChatResult.Failed));
        progress.BeginChat(1);
        progress.CompleteChat(1, Outcome(GlobalChatResult.Summarized));

        // Assert
        progress.CompletedWeight.Should().Be(progress.TotalWeight);
        progress.OverallPercent.Should().Be(100);
    }

    [Fact]
    public void Progress_KeepsTheStartingSelections_ForResume()
    {
        // Arrange & Act
        var progress = GlobalRuns.Of(1, 1);

        // Assert
        progress.Selections.Select(selection => selection.Id.Id).Should().Equal("0", "1");
    }

    [Fact]
    public void Progress_Elapsed_FreezesOnFinish()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var progress = GlobalRuns.Of(clock, 1);
        clock.Advance(TimeSpan.FromSeconds(5));
        progress.Finish(cancelled: false);

        // Act
        clock.Advance(TimeSpan.FromMinutes(1));

        // Assert
        progress.Elapsed.Should().Be(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Progress_PaceAndEta_CountOnlyTheDownloadedWeight()
    {
        // Arrange — a fresh chat skips at once; the second chat downloads its 20 000 messages in 20 chunks.
        var clock = new FakeTimeProvider();
        var progress = GlobalRuns.Of(clock, 80_000, 20_000);
        progress.AssignDownloadWeights([0, 20_000]);

        progress.BeginChat(0);
        progress.CompleteChat(0, Outcome(GlobalChatResult.Skipped));
        progress.BeginChat(1);

        // Act
        clock.Advance(TimeSpan.FromMinutes(1));
        progress.UpdateChunkProgress(loadedChunks: 5, expectedChunks: 20);

        // Assert — 5 000 messages (50 requests) in the minute spent downloading, 15 000 (150 requests) to go.
        progress.ApproxDownloadedMessagesPerMinute.Should().BeApproximately(5_000, 0.001);
        progress.EstimatedTimeLeft.Should().Be(TimeSpan.FromMinutes(3));
        progress.OverallPercent.Should().Be(85, "the bar still counts the skipped chat's messages");
    }

    [Fact]
    public void Progress_WithEverythingFromTheCache_ShowsNoPaceOrEta()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var progress = GlobalRuns.Of(clock, 100, 300);
        progress.AssignDownloadWeights([0, 0]);

        progress.BeginChat(0);
        clock.Advance(TimeSpan.FromMinutes(1));

        // Act
        progress.CompleteChat(0, Outcome(GlobalChatResult.Summarized));
        progress.BeginChat(1);
        clock.Advance(TimeSpan.FromMinutes(1));

        // Assert
        progress.ApproxDownloadedMessagesPerMinute.Should().BeNull();
        progress.EstimatedTimeLeft.Should().BeNull();
    }

    [Fact]
    public void Progress_OnACleanCache_KeepsTheWholeRunExtrapolation()
    {
        // Arrange — nothing cached: every request is a download, so the estimate equals elapsed · remaining / processed.
        var clock = new FakeTimeProvider();
        var progress = GlobalRuns.Of(clock, 100, 300);
        progress.AssignDownloadWeights([100, 300]);

        progress.BeginChat(0);
        clock.Advance(TimeSpan.FromMinutes(1));
        progress.CompleteChat(0, Outcome(GlobalChatResult.Summarized));

        // Act
        progress.BeginChat(1);
        progress.UpdateChunkProgress(loadedChunks: 1, expectedChunks: 3);
        clock.Advance(TimeSpan.FromMinutes(1));

        // Assert — 200 of 400 messages, 2 of 4 requests, in 2 minutes.
        progress.ApproxDownloadedMessagesPerMinute.Should().BeApproximately(100, 0.001);
        progress.EstimatedTimeLeft.Should().Be(TimeSpan.FromMinutes(2));
    }

    [Fact]
    public void Progress_CachedBaseReload_IsNotCountedAsDownload()
    {
        // Arrange — 900 of the chat's 1 000 messages are cached; its chunk loop only re-reads them.
        var clock = new FakeTimeProvider();
        var progress = GlobalRuns.Of(clock, 1_000);
        progress.AssignDownloadWeights([100]);
        progress.BeginChat(0);

        // Act
        progress.UpdateChunkProgress(loadedChunks: 9, expectedChunks: 9);
        clock.Advance(TimeSpan.FromMinutes(1));

        // Assert — the new tail's one request is still to come, at the picker's cost.
        progress.ApproxDownloadedMessagesPerMinute.Should().BeNull();
        progress.EstimatedTimeLeft.Should().Be(GlobalDownloadEstimate.TimePerRequest);
    }

    [Fact]
    public void Progress_EstimatedTimeLeft_CountsTheRequestsOfTheChatsLeft()
    {
        // Arrange — 250 messages are 3 requests, a one-message chat 1, a skipped chat none.
        var progress = GlobalRuns.Of(250, 1, 1, 400);
        progress.AssignDownloadWeights([250, 1, 1, 0]);

        // Act & Assert
        progress.EstimatedTimeLeft.Should().Be(5 * GlobalDownloadEstimate.TimePerRequest);

        progress.BeginChat(0);
        progress.CompleteChat(0, Outcome(GlobalChatResult.Summarized));
        progress.EstimatedTimeLeft.Should().Be(2 * GlobalDownloadEstimate.TimePerRequest);

        progress.BeginChat(1);
        progress.UpdateChunkProgress(loadedChunks: 1, expectedChunks: 1);
        progress.EstimatedTimeLeft.Should().Be(GlobalDownloadEstimate.TimePerRequest);
    }

    [Fact]
    public void Progress_EstimatedTimeLeft_IgnoresTheFloodFreeBurstOfTheFirstSeconds()
    {
        // Arrange — Telegram answers the first 31 requests within seconds, then makes the run wait.
        var clock = new FakeTimeProvider();
        var progress = GlobalRuns.Of(clock, 10_000);
        progress.AssignDownloadWeights([10_000]);
        progress.BeginChat(0);
        progress.UpdateChunkProgress(loadedChunks: 31, expectedChunks: 100);

        // Act
        clock.Advance(TimeSpan.FromSeconds(30));

        // Assert
        progress.EstimatedTimeLeft.Should().Be(69 * GlobalDownloadEstimate.TimePerRequest);

        clock.Advance(TimeSpan.FromSeconds(32));
        progress.EstimatedTimeLeft.Should().Be(TimeSpan.FromSeconds(69 * 2));
    }

    [Fact]
    public void Progress_DownloadPace_IsNullWithoutEnoughSignal()
    {
        // Arrange — real download weight, but the elapsed gate has not passed.
        var progress = GlobalRuns.Of(1_000);
        progress.AssignDownloadWeights([1_000]);
        progress.BeginChat(0);

        // Act
        progress.CompleteChat(0, Outcome(GlobalChatResult.Summarized));

        // Assert
        progress.ApproxDownloadedMessagesPerMinute.Should().BeNull();

        // A run that has not been weighed yet: never a pace.
        GlobalRuns.Of(1, 1, 1).ApproxDownloadedMessagesPerMinute.Should().BeNull();
    }

    [Fact]
    public void Progress_EstimatedTimeLeft_UsesThePickersCostWithoutEnoughElapsedTime_AndIsNullAfterFinish()
    {
        // Arrange
        var progress = GlobalRuns.Of(100, 100);
        progress.AssignDownloadWeights([100, 100]);

        // The run just started: the elapsed gate must suppress the extrapolation.
        progress.BeginChat(0);

        // Act
        progress.CompleteChat(0, Outcome(GlobalChatResult.Summarized));

        // Assert
        progress.EstimatedTimeLeft.Should().Be(GlobalDownloadEstimate.TimePerRequest);

        progress.Finish(cancelled: false);
        progress.EstimatedTimeLeft.Should().BeNull();
    }

    [Fact]
    public void Progress_EstimatedTimeLeft_IsNullBeforeTheRunIsWeighed()
    {
        // Arrange & Act
        var progress = GlobalRuns.Of(100, 100);

        // Assert
        progress.EstimatedTimeLeft.Should().BeNull();
    }

    [Fact]
    public void Progress_AssignDownloadWeights_RejectsAMismatchedCount()
    {
        // Arrange
        var progress = GlobalRuns.Of(1, 1);

        // Act
        var assign = () => progress.AssignDownloadWeights([1]);

        // Assert
        assign.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Progress_RequestCancellation_FlipsTheCooperativeFlag()
    {
        // Arrange & Act
        var progress = GlobalRuns.Of(1);

        // Assert
        progress.CancellationRequested.Should().BeFalse();

        progress.RequestCancellation();

        progress.CancellationRequested.Should().BeTrue();
    }

    [Fact]
    public void Progress_Finish_MarksCancelledAndStopsRunning()
    {
        // Arrange
        var progress = GlobalRuns.Of(1);

        // Act
        progress.Finish(cancelled: true);

        // Assert
        progress.IsRunning.Should().BeFalse();
        progress.WasCancelled.Should().BeTrue();
    }

    [Fact]
    public void Chats_StartQueued_MarkTheCurrentOne_AndTakeEachOutcome()
    {
        // Arrange
        var progress = GlobalRuns.Of(10, 20, 30, 40);
        progress.BeginChat(0);
        progress.CompleteChat(0, Outcome(GlobalChatResult.Summarized));
        progress.CompleteChat(1, Outcome(GlobalChatResult.Failed, "chat not found"));

        // Act
        progress.BeginChat(2);
        var chats = progress.SnapshotChats();

        // Assert
        chats.Select(chat => chat.State).Should().Equal(
            GlobalRunChatState.Summarized, GlobalRunChatState.Failed, GlobalRunChatState.Current, GlobalRunChatState.Queued);
        chats[1].Reason.Should().Be("chat not found");
        chats.Select(chat => chat.Chat.Name).Should().Equal("chat 0", "chat 1", "chat 2", "chat 3");
        progress.CurrentChat.Should().BeSameAs(chats[2].Chat);
    }

    [Fact]
    public void Chats_MapEveryOutcomeToItsState()
    {
        // Arrange
        var progress = GlobalRuns.Of(1, 1, 1);

        // Act
        progress.CompleteChat(0, Outcome(GlobalChatResult.Skipped));
        progress.CompleteChat(1, Outcome(GlobalChatResult.Empty));
        progress.Finish(cancelled: true);

        // Assert
        progress.SnapshotChats().Select(chat => chat.State).Should().Equal(
            GlobalRunChatState.Skipped, GlobalRunChatState.Empty, GlobalRunChatState.Queued);
    }

    [Fact]
    public void RecentlyFinished_IsNewestFirst_AndCappedAtTheAskedCount()
    {
        // Arrange
        var progress = GlobalRuns.Of(1, 1, 1, 1, 1);

        // Act
        for (var index = 0; index < 5; index++)
        {
            progress.BeginChat(index);
            progress.CompleteChat(index, Outcome(GlobalChatResult.Summarized));
        }

        // Assert
        progress.SnapshotRecentlyFinished(3).Select(chat => chat.Chat.Name).Should().Equal("chat 4", "chat 3", "chat 2");
        progress.SnapshotRecentlyFinished(10).Should().HaveCount(5);
    }

    [Fact]
    public void RecentlyFinished_TimesEachChatFromItsStart_AndNotAChatThatNeverBegan()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var progress = GlobalRuns.Of(clock, 1, 1);
        progress.BeginChat(0);
        clock.Advance(TimeSpan.FromSeconds(3));

        // Act
        progress.CompleteChat(0, Outcome(GlobalChatResult.Summarized));
        progress.CompleteChat(1, Outcome(GlobalChatResult.Failed));

        // Assert
        var finished = progress.SnapshotRecentlyFinished(10);
        finished[0].Duration.Should().BeNull("the chat failed before it began");
        finished[1].Duration.Should().Be(TimeSpan.FromSeconds(3));
    }

    [Fact]
    public void Stage_FollowsTheChatFromPreparingThroughItsChunksToSummarizing()
    {
        // Arrange — the first chat downloads in full, the second re-reads 900 cached messages of its 1 000.
        var progress = GlobalRuns.Of(500, 1_000);
        progress.AssignDownloadWeights([500, 100]);

        // Act & Assert
        progress.BeginChat(0);
        progress.CurrentStage.Should().Be(GlobalChatStage.Preparing);

        progress.UpdateChunkProgress(loadedChunks: 1, expectedChunks: 5);
        progress.CurrentStage.Should().Be(GlobalChatStage.Downloading);

        progress.EnterStage(GlobalChatStage.Summarizing);
        progress.CurrentStage.Should().Be(GlobalChatStage.Summarizing);

        progress.CompleteChat(0, Outcome(GlobalChatResult.Summarized));
        progress.BeginChat(1);
        progress.CurrentStage.Should().Be(GlobalChatStage.Preparing);

        progress.UpdateChunkProgress(loadedChunks: 3, expectedChunks: 9);
        progress.CurrentStage.Should().Be(GlobalChatStage.LoadingCache);
    }

    [Fact]
    public void NotifyThrottled_PublishesAtMostOncePerIntervalOfTheRunsClock()
    {
        // Arrange
        var clock = new FakeTimeProvider();
        var progress = GlobalRuns.Of(clock, 100);
        var notifier = new CircuitNotifier();
        var published = 0;
        notifier.StateChanged += (_, _) => published++;

        // Act
        progress.NotifyThrottled(notifier);
        progress.NotifyThrottled(notifier);
        clock.Advance(TimeSpan.FromMilliseconds(199));
        progress.NotifyThrottled(notifier);
        var withinInterval = published;
        clock.Advance(TimeSpan.FromMilliseconds(1));
        progress.NotifyThrottled(notifier);

        // Assert
        withinInterval.Should().Be(1);
        published.Should().Be(2);
    }

    [Fact]
    public void ProviderWait_HoldsThePauseWhileItLasts_AndEndsWithItOrWithTheChat()
    {
        // Arrange
        var progress = GlobalRuns.Of(100, 100);
        var wait = new ProviderWait("Lumen", DateTimeOffset.UnixEpoch);
        progress.BeginChat(0);

        // Act
        progress.BeginProviderWait(wait);
        var waiting = progress.CurrentWait;
        progress.EndProviderWait();
        var afterThePause = progress.CurrentWait;
        progress.BeginProviderWait(wait);
        progress.CompleteChat(0, Outcome(GlobalChatResult.Summarized));

        // Assert
        waiting.Should().BeSameAs(wait);
        afterThePause.Should().BeNull();
        progress.CurrentWait.Should().BeNull();
    }

    private static GlobalChatOutcome Outcome(GlobalChatResult result, string? reason = null) =>
        new() { Id = "chat", Name = "chat", Result = result, Reason = reason };
}
