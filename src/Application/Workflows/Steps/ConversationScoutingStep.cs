using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using Serilog;

using WorkflowCore.Interface;
using WorkflowCore.Models;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>Counts and photos run as independent passes, so a photo stuck in FLOOD_WAIT never holds up counts.
/// Each kind has its own stores: a user, a basic group and a channel can share a raw numeric id.</summary>
public abstract class ConversationScoutingStep<TConversation> : ProviderStep
    where TConversation : class, IConversationSource
{
    internal const int MaxParallelMessageCounts = 4;
    internal const int MaxParallelPhotoDownloads = 3;
    private static readonly TimeSpan UiRefreshInterval = TimeSpan.FromMilliseconds(200);

    private readonly NotificationThrottle _uiRefresh = new(UiRefreshInterval, TimeProvider.System);

    protected abstract ConversationKind Kind { get; }

    protected abstract TConversation[] Conversations { get; }

    protected abstract ISet<DialogId> LoadedPhotoIds { get; }

    protected abstract ISet<DialogId> FailedPhotoIds { get; }

    protected abstract DialogId IdOf(TConversation conversation);

    /// <summary>Null when the conversation cannot be addressed, which skips its count.</summary>
    protected abstract DtoInputPeer? InputPeerOf(TConversation conversation);

    /// <summary>Null when there is no photo to fetch; the conversation's photo then counts as resolved.</summary>
    protected abstract ScoutedPhoto? PhotoOf(TConversation conversation);

    protected abstract void SetScouting(bool isScouting);

    protected virtual ScoutingTargets SelectTargets(CancellationToken cancellationToken)
    {
        var conversations = Conversations;
        return new ScoutingTargets(conversations, conversations);
    }

    protected virtual void ResetPhotoProgress()
    {
        lock (AppState.Lock)
        {
            LoadedPhotoIds.Clear();
            FailedPhotoIds.Clear();
        }
    }

    protected override async Task<ExecutionResult> RunAsync(IDataProvider provider, IStepExecutionContext context)
    {
        var cancellationToken = context.CancellationToken;
        // MainLayout assigns the cache right after the provider, before any scout starts.
        if (AppState.Services.CacheService is not { } cache)
            return ExecutionResult.Next();

        var targets = SelectTargets(cancellationToken);
        if (targets.Counts.Count == 0)
            return ExecutionResult.Next();

        Log.Debug("{Step}: Scouting {Count} {Kind} conversations (counts and photos independently)",
            GetType().Name, targets.Counts.Count, Kind);

        ResetPhotoProgress();

        var countCalls = new OptionalCallRound();
        var photoCalls = new OptionalCallRound();
        SetScouting(true);
        try
        {
            var messageCountsTask = DrainAsync(
                targets.Counts, MaxParallelMessageCounts,
                (conversation, token) => LoadMessageCountAsync(provider, cache, conversation, countCalls, token), cancellationToken);
            var photosTask = DrainAsync(
                targets.Photos, MaxParallelPhotoDownloads,
                (conversation, token) => LoadAndTrackPhotoAsync(provider, cache, conversation, photoCalls, token), cancellationToken, RecordPhotoFailure);
            await Task.WhenAll(messageCountsTask, photosTask).ConfigureAwait(false);
        }
        finally
        {
            SetScouting(false);
            AppState.Notifier.StateHasChangedSafe(StateTopic.Scouting);
        }

        return ExecutionResult.Next();
    }

    private async Task DrainAsync(
        IEnumerable<TConversation> conversations,
        int parallelism,
        Func<TConversation, CancellationToken, Task> loadAsync,
        CancellationToken cancellationToken,
        Action<TConversation>? onPermanentFailure = null)
    {
        var options = new ParallelOptions { MaxDegreeOfParallelism = parallelism, CancellationToken = cancellationToken };
        await Parallel.ForEachAsync(conversations, options, async (conversation, token) =>
        {
            try
            {
                await loadAsync(conversation, token).ConfigureAwait(false);

                // The final state is flushed when the step ends.
                if (_uiRefresh.TryEnter())
                    AppState.Notifier.StateHasChangedSafe(StateTopic.Scouting);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // A fault outside the provider's calls, which answer through OptionalAsync: thrown on, it would fail the
                // step, and WorkflowCore retries a failed step forever.
                Log.Error(ex, "Scouting {Kind} conversation {ConversationId} failed; skipping it", Kind, IdOf(conversation).Id);
                onPermanentFailure?.Invoke(conversation);
            }
        }).ConfigureAwait(false);
    }

    private void RecordPhotoFailure(TConversation conversation)
    {
        lock (AppState.Lock)
            FailedPhotoIds.Add(IdOf(conversation));
    }

    private async Task LoadMessageCountAsync(
        IDataProvider provider, ICacheService cache, TConversation conversation, OptionalCallRound calls, CancellationToken cancellationToken)
    {
        if (InputPeerOf(conversation) is not { } inputPeer)
            return;

        var id = IdOf(conversation);
        var countStore = MessageCacheStores.Count(Kind);
        if (AppState.Caches(UserSettings.CacheMessagesCount))
        {
            var (found, cachedEntry) = await cache.TryGet(id, countStore, cancellationToken).ConfigureAwait(false);
            if (found && cachedEntry is int cachedCount)
            {
                conversation.MessagesCount = cachedCount;
                return;
            }
        }

        var counted = await WorkflowRetryHelper.OptionalAsync(
            async token => { conversation.MessagesCount = await provider.GetMessagesCount(inputPeer, token).ConfigureAwait(false); },
            $"{GetType().Name}.MessageCount:{id.Id}",
            "the list shows no count for it",
            cancellationToken,
            round: calls).ConfigureAwait(false);

        if (counted && AppState.Caches(UserSettings.CacheMessagesCount) && conversation.MessagesCount is { } count)
            await cache.Save(id, count, countStore, cancellationToken).ConfigureAwait(false);
    }

    private async Task LoadAndTrackPhotoAsync(
        IDataProvider provider, ICacheService cache, TConversation conversation, OptionalCallRound calls, CancellationToken cancellationToken)
    {
        // Without photos the list keeps the generated avatar, and the conversation counts as resolved.
        if (AppState.Services.Has(ProviderCapabilities.Photos) && PhotoOf(conversation) is { } photo
            && !await LoadPhotoAsync(provider, cache, photo, calls, cancellationToken).ConfigureAwait(false))
        {
            RecordPhotoFailure(conversation);
            return;
        }

        lock (AppState.Lock)
            LoadedPhotoIds.Add(IdOf(conversation));
    }

    /// <returns>Whether the photo was found; without it the list keeps the generated avatar.</returns>
    private async Task<bool> LoadPhotoAsync(
        IDataProvider provider, ICacheService cache, ScoutedPhoto photo, OptionalCallRound calls, CancellationToken cancellationToken)
    {
        if (AppState.Caches(UserSettings.CachePhotos))
        {
            var (found, cachedEntry) = await cache.TryGet(photo.OwnerId, MessageCacheStores.Photos(Kind), cancellationToken).ConfigureAwait(false);
            if (found && cachedEntry is DtoUserPhoto cached)
            {
                photo.Apply(cached.PhotoSrc);
                return true;
            }
        }

        // No bytes is an answer too: a chat without a photo.
        byte[]? photoBytes = null;
        if (!await WorkflowRetryHelper.OptionalAsync(
                async token => { photoBytes = await photo.FetchAsync(provider, token).ConfigureAwait(false); },
                $"{GetType().Name}.Photo:{photo.OwnerId}",
                "the list keeps the generated avatar",
                cancellationToken,
                round: calls).ConfigureAwait(false))
            return false;

        var imageSrc = photoBytes.ToImageDataUri();
        photo.Apply(imageSrc);

        if (AppState.Caches(UserSettings.CachePhotos))
        {
            var cachedPhoto = new DtoUserPhoto { UserId = photo.OwnerId, PhotoSrc = imageSrc };
            await cache.Save(photo.OwnerId, cachedPhoto, MessageCacheStores.Photos(Kind), cancellationToken).ConfigureAwait(false);
        }

        return true;
    }

    protected sealed record ScoutingTargets(IReadOnlyCollection<TConversation> Counts, IEnumerable<TConversation> Photos);

    /// <param name="OwnerId">The cache id: the conversation's own, or the partner's for a private dialog.</param>
    protected sealed record ScoutedPhoto(
        string OwnerId,
        Func<IDataProvider, CancellationToken, Task<byte[]>> FetchAsync,
        Action<string?> Apply);
}
