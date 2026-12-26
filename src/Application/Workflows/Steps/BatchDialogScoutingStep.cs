using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.Application.Workflows.Steps;

/// <summary>Counts come from a snapshot of the queue, photos from the live queue, so a mid-scout
/// <c>Prioritize()</c> reorders which avatars download next.</summary>
public class BatchDialogScoutingStep : ConversationScoutingStep<DtoDialog>
{
    protected override ConversationKind Kind => ConversationKind.Private;

    protected override DtoDialog[] Conversations => AppState.Dialogs;

    protected override ISet<DialogId> LoadedPhotoIds => AppState.LoadedPhotoDialogIds;

    protected override ISet<DialogId> FailedPhotoIds => AppState.FailedPhotoDialogIds;

    protected override DialogId IdOf(DtoDialog dialog) => dialog.Id;

    protected override DtoInputPeer? InputPeerOf(DtoDialog dialog) => dialog.Recipient is { } user
        ? new DtoInputPeer { Id = user.Id, PeerType = DtoInputPeerType.User, AccessHash = user.AccessHash }
        : null;

    protected override ScoutedPhoto? PhotoOf(DtoDialog dialog) => dialog.Recipient is { } user
        ? new ScoutedPhoto(user.Id, (provider, token) => provider.GetPhoto(user, token), photoSrc => user.SetPhoto(photoSrc, overwriteIfExists: true))
        : null;

    protected override void SetScouting(bool isScouting) => AppState.IsScouting = isScouting;

    protected override ScoutingTargets SelectTargets(CancellationToken cancellationToken)
    {
        List<DtoDialog> countTargets;
        DtoDialog[] scoutedDialogs;
        lock (AppState.Lock)
        {
            countTargets = [.. AppState.DialogScoutingQueue];
            scoutedDialogs = Conversations;
        }

        return new ScoutingTargets(countTargets, DequeueLivePhotoTargets(scoutedDialogs, cancellationToken));
    }

    // A drain may take several runs; QueueDialogScoutingStep resets the progress once, when it fills the queue.
    protected override void ResetPhotoProgress()
    {
    }

    private IEnumerable<DtoDialog> DequeueLivePhotoTargets(DtoDialog[] scoutedDialogs, CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DtoDialog dialog;
            lock (AppState.Lock)
            {
                // A list refresh swaps the array and refills the queue under this lock; the new dialogs belong to the
                // refresh's own scout, whose count snapshot would not see the ones taken here.
                if (AppState.DialogScoutingQueue.Count == 0 || !ReferenceEquals(AppState.Dialogs, scoutedDialogs))
                    yield break;
                dialog = AppState.DialogScoutingQueue.First!.Value;
                AppState.DialogScoutingQueue.RemoveFirst();
            }
            yield return dialog;
        }
    }
}
