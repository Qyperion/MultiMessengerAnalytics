using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Workflows.Steps;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Workflows.Steps;

[Collection(NoRetryDelay.Collection)]
public class BatchDialogScoutingStepTests
{
    [Fact]
    public async Task RunAsync_WhenProviderIsMissing_CompletesWithoutDequeuingDialogs()
    {
        // Arrange
        var appState = new ScopedAppState();
        appState.DialogScoutingQueue.AddLast(WorkflowTestFactory.Dialog("dialog-1"));
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.DialogScoutingQueue.Should().ContainSingle();
    }

    [Fact]
    public async Task RunAsync_WhenQueueIsEmpty_DoesNotCallProvider()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessagesCountCalls.Should().Be(0);
        provider.GetPhotoCalls.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_WhenDialogHasNoRecipient_SkipsCountAndPhoto()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        appState.DialogScoutingQueue.AddLast(new DtoDialog { Id = "dialog-no-recipient" });
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessagesCountCalls.Should().Be(0);
        provider.GetPhotoCalls.Should().Be(0);
        appState.DialogScoutingQueue.Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_DrainsEntireQueueForBothCountsAndPhotos()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        WorkflowTestFactory.AddDialogs(appState, 16);
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessagesCountCalls.Should().Be(16);
        provider.GetPhotoCalls.Should().Be(16);
        appState.DialogScoutingQueue.Should().BeEmpty();
        appState.IsScouting.Should().BeFalse();
    }

    [Fact]
    public async Task RunAsync_WhenMessageCountCacheHit_UsesCacheWithoutCountProviderCall()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-cache");
        cache.Seed(dialog.Id, CacheConstants.MessagesCountStoreName, 44);
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CacheMessagesCount);
        appState.DialogScoutingQueue.AddLast(dialog);
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        dialog.MessagesCount.Should().Be(44);
        provider.GetMessagesCountCalls.Should().Be(0);
        provider.GetPhotoCalls.Should().Be(1);
    }

    [Fact]
    public async Task RunAsync_ProviderWithoutPhotos_CountsAndResolvesEveryPhotoWithoutAsking()
    {
        // Arrange
        var provider = new FakeDataProvider { Capabilities = ProviderSets.AllCapabilities & ~ProviderCapabilities.Photos };
        provider.CountHandlers.Enqueue((_, _) => Task.FromResult(12));
        var dialog = WorkflowTestFactory.Dialog("dialog-local");
        var appState = WorkflowTestFactory.State(provider);
        appState.DialogScoutingQueue.AddLast(dialog);
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        dialog.MessagesCount.Should().Be(12);
        provider.GetPhotoCalls.Should().Be(0);
        appState.LoadedPhotoDialogIds.Should().ContainSingle().Which.Should().Be(dialog.Id);
    }

    [Fact]
    public async Task RunAsync_WhenPhotoCacheHit_AppliesCachedPhotoWithoutPhotoProviderCall()
    {
        // Arrange
        var provider = new FakeDataProvider();
        provider.CountHandlers.Enqueue((_, _) => Task.FromResult(5));
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-photo");
        cache.Seed(dialog.Recipient!.Id, CacheConstants.PhotosStoreName, new DtoUserPhoto { UserId = dialog.Recipient.Id, PhotoSrc = "data:image/png;base64,cached" });
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CachePhotos);
        appState.DialogScoutingQueue.AddLast(dialog);
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        dialog.Recipient!.Photo!.PhotoSrc.Should().Be("data:image/png;base64,cached");
        provider.GetPhotoCalls.Should().Be(0);
    }

    [Fact]
    public async Task RunAsync_WhenMessageCountCacheMiss_CallsProviderAndSavesCount()
    {
        // Arrange
        var provider = new FakeDataProvider();
        provider.CountHandlers.Enqueue((_, _) => Task.FromResult(77));
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-miss");
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CacheMessagesCount);
        appState.DialogScoutingQueue.AddLast(dialog);
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        dialog.MessagesCount.Should().Be(77);
        var inputPeer = provider.CountInputPeers.Should().ContainSingle().Subject;
        inputPeer.Id.Should().Be(dialog.Recipient!.Id);
        inputPeer.AccessHash.Should().Be(dialog.Recipient.AccessHash);
        cache.SavedEntries.Should().Contain(x => x.Id == dialog.Id && x.Store == CacheConstants.MessagesCountStoreName && (int)x.Entry == 77);
    }

    [Theory]
    [MemberData(nameof(WorkflowTestFactory.EmptyPhotoPayloads), MemberType = typeof(WorkflowTestFactory))]
    public async Task RunAsync_WhenPhotoProviderReturnsNoBytes_SavesEmptyPhotoEntryWithoutException(byte[] photoBytes)
    {
        // Arrange
        var provider = new FakeDataProvider();
        provider.PhotoHandlers.Enqueue((_, _) => Task.FromResult(photoBytes!));
        var cache = new FakeCacheService();
        var dialog = WorkflowTestFactory.Dialog("dialog-null-photo");
        var appState = WorkflowTestFactory.State(provider, cache, UserSettings.EnableCaching | UserSettings.CachePhotos);
        appState.DialogScoutingQueue.AddLast(dialog);
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        dialog.Recipient!.Photo.Should().BeNull();
        var savedPhoto = cache.SavedEntries.Should().ContainSingle(x => x.Id == dialog.Recipient.Id && x.Store == CacheConstants.PhotosStoreName).Subject;
        ((DtoUserPhoto)savedPhoto.Entry).PhotoSrc.Should().BeNull();
    }

    [Fact]
    public async Task RunAsync_WhenOneDialogFails_ProcessesOtherDialogs()
    {
        // Arrange
        var provider = new FakeDataProvider();
        const string failedUserId = "failed-user";
        Func<DtoInputPeer, CancellationToken, Task<int>> byPeer = (peer, _) =>
            peer.Id == failedUserId ? throw new InvalidOperationException("boom") : Task.FromResult(22);
        provider.CountHandlers.Enqueue(byPeer);
        provider.CountHandlers.Enqueue(byPeer);
        var appState = WorkflowTestFactory.State(provider);
        var failed = WorkflowTestFactory.Dialog("failed", WorkflowTestFactory.User(failedUserId));
        var succeeded = WorkflowTestFactory.Dialog("succeeded");
        appState.DialogScoutingQueue.AddLast(failed);
        appState.DialogScoutingQueue.AddLast(succeeded);
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        failed.MessagesCount.Should().BeNull();
        succeeded.MessagesCount.Should().Be(22);
    }

    [Fact]
    public async Task RunAsync_WhenCancellationIsRequested_PropagatesCancellation()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        appState.DialogScoutingQueue.AddLast(WorkflowTestFactory.Dialog("dialog-cancel"));
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        var act = () => step.RunAsync(new FakeStepExecutionContext(appState, cts.Token));

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task RunAsync_RecordsScoutedDialogsAsPhotoLoaded()
    {
        // Arrange
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        WorkflowTestFactory.AddDialogs(appState, 5);
        var expectedIds = appState.DialogScoutingQueue.Select(dialog => dialog.Id).ToArray();
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.LoadedPhotoDialogIds.Should().BeEquivalentTo(expectedIds);
    }

    [Fact]
    public async Task RunAsync_WhenPhotoFailsPermanently_DoesNotRecordDialogAsPhotoLoaded()
    {
        // Arrange
        var provider = new FakeDataProvider();
        provider.PhotoHandlers.Enqueue((_, _) => throw new InvalidOperationException("boom"));
        var appState = WorkflowTestFactory.State(provider);
        var dialog = WorkflowTestFactory.Dialog("photo-fail");
        appState.DialogScoutingQueue.AddLast(dialog);
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.LoadedPhotoDialogIds.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunAsync_AfterAPhotoFailureThatLasts_AsksNoMorePhotos_ButCountsEveryDialog(bool sessionEnded)
    {
        // Arrange
        const int dialogsCount = 16;
        var provider = new FakeDataProvider { PhotoHandler = (_, _) => throw WorkflowTestFactory.LastingFailure(sessionEnded) };
        var appState = WorkflowTestFactory.State(provider);
        WorkflowTestFactory.AddDialogs(appState, dialogsCount);
        var dialogIds = appState.DialogScoutingQueue.Select(dialog => dialog.Id).ToArray();
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetPhotoCalls.Should().BeLessThanOrEqualTo(BatchDialogScoutingStep.MaxParallelPhotoDownloads);
        appState.FailedPhotoDialogIds.Should().BeEquivalentTo(dialogIds);
        appState.LoadedPhotoDialogIds.Should().BeEmpty();
        provider.GetMessagesCountCalls.Should().Be(dialogsCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunAsync_AfterACountFailureThatLasts_AsksNoMoreCounts_ButLoadsEveryPhoto(bool sessionEnded)
    {
        // Arrange
        const int dialogsCount = 16;
        var provider = new FakeDataProvider();
        for (var i = 0; i < dialogsCount; i++)
            provider.CountHandlers.Enqueue((_, _) => throw WorkflowTestFactory.LastingFailure(sessionEnded));
        var appState = WorkflowTestFactory.State(provider);
        WorkflowTestFactory.AddDialogs(appState, dialogsCount);
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        provider.GetMessagesCountCalls.Should().BeLessThanOrEqualTo(BatchDialogScoutingStep.MaxParallelMessageCounts);
        provider.GetPhotoCalls.Should().Be(dialogsCount);
        appState.LoadedPhotoDialogIds.Should().HaveCount(dialogsCount);
    }

    [Fact]
    public async Task RunAsync_WhenAListRefreshReplacesTheDialogs_LeavesTheNewDialogsQueued()
    {
        // Arrange — one more old dialog than photo workers, so the old queue cannot run dry before the refresh swaps it.
        var provider = new FakeDataProvider();
        var appState = WorkflowTestFactory.State(provider);
        var oldDialogs = Enumerable.Range(0, 4).Select(i => WorkflowTestFactory.Dialog($"old-{i}")).ToArray();
        var newDialogs = Enumerable.Range(0, 4).Select(i => WorkflowTestFactory.Dialog($"new-{i}")).ToArray();
        appState.Dialogs = oldDialogs;
        foreach (var dialog in oldDialogs)
            appState.DialogScoutingQueue.AddLast(dialog);

        // The refresh lands while the first photo is in flight, and no photo finishes before it.
        var swapped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        provider.PhotoHandler = async (_, _) =>
        {
            using (appState.Lock.EnterScope())
            {
                if (!swapped.Task.IsCompleted)
                {
                    appState.DialogScoutingQueue.Clear();
                    appState.Dialogs = newDialogs;
                    foreach (var dialog in newDialogs)
                        appState.DialogScoutingQueue.AddLast(dialog);
                    swapped.SetResult();
                }
            }

            await swapped.Task;
            return [];
        };
        var step = new BatchDialogScoutingStep { AppState = appState };

        // Act
        await step.RunAsync(new FakeStepExecutionContext(appState));

        // Assert
        appState.DialogScoutingQueue.Should().Equal(newDialogs);
    }
}
