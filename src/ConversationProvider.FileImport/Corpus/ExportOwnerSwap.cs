using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>Every id of one user in a chat's rows and lists made another's: the owner of a joining corpus the earlier
/// session's own, the stand-in of an owner nothing had told (<see cref="ExportOwnerPlaceholder"/>) the owner, the partner
/// of a later part of a chat with one person the earlier part's (<see cref="AssembledChat"/>). With no user to make it
/// (<see cref="To"/> null), the user is taken out of the roster, the reactions and the events, and an event of no one
/// else is left out. The chat with oneself carries the owner's id as its own.</summary>
internal sealed record ExportOwnerSwap(string FromId, DtoUser? To)
{
    /// <returns>Null when the joining owner stays as it is.</returns>
    public static ExportOwnerSwap? Of(ExportCorpusMeta joining, ExportCorpusMeta? earlier, Func<ImportedOwner, ImportedOwner, DtoUser> ownerInto)
    {
        if (ImportedOwnerOf(joining) is not { } joiningOwner || earlier is null || ImportedOwnerOf(earlier) is not { } earlierOwner)
            return null;

        var into = ownerInto(joiningOwner, earlierOwner);
        return into == joiningOwner.User ? null : new ExportOwnerSwap(joiningOwner.User.Id.Id, into);
    }

    /// <param name="owner">The account's own user; null, or one with no id, when no author is the account's.</param>
    public static ExportOwnerSwap OfPlaceholder(DtoUser? owner) =>
        new(ExportOwnerPlaceholder.UserId, owner is { Id.Id.Length: > 0 } ? owner : null);

    /// <returns>Null for a corpus no author of which is the account's own.</returns>
    public static ImportedOwner? ImportedOwnerOf(ExportCorpusMeta meta) =>
        meta.Owner is { Id.Id: { Length: > 0 } } owner ? new ImportedOwner(owner, meta.OwnerSource == ExportOwnerSource.Picked) : null;

    public string IdOf(string id) => id == FromId ? To?.Id.Id ?? string.Empty : id;

    public DtoUser UserOf(DtoUser user) => user.Id.Id == FromId && To is { } to ? to with { } : user;

    public ExportSummary ApplyTo(ExportSummary summary) =>
        summary.Owner is { } owner && owner.Id.Id == FromId ? summary with { Owner = To is { } to ? to with { } : null } : summary;

    /// <returns>False for an event of no one but the user taken out, which is then left out.</returns>
    public bool ApplyTo(DtoMessage message)
    {
        message.FromId = IdOf(message.FromId);
        foreach (var reaction in message.Reactions ?? [])
            reaction.ReactorUserIds = reaction.ReactorUserIds is { } reactors ? IdsOf(reactors) : null;

        if (message.ServiceAction is { } action)
        {
            action.ActorUserId = IdOf(action.ActorUserId);
            if (action.AffectedUserIds is { Count: > 0 } affected)
            {
                action.AffectedUserIds = IdsOf(affected);
                if (action.AffectedUserIds.Count == 0)
                    return false;
            }
        }

        if (message.ForwardInfo is { } forward)
            forward.SourceUserId = IdOf(forward.SourceUserId);

        // A line of the service stays when its actor is taken out: it no longer names anyone.
        if (message.ServiceEvent is { ActorUserId: { } actor } serviceEvent)
            serviceEvent.ActorUserId = IdOf(actor) is { Length: > 0 } id ? id : null;

        return true;
    }

    // The user made one already in the roster is in it once.
    public DtoChatRoster ApplyTo(DtoChatRoster roster) => roster with
    {
        Users =
        [
            .. roster.Users
                .Where(user => To is not null || user.Id.Id != FromId)
                .Select(UserOf)
                .DistinctBy(user => user.Id.Id, StringComparer.Ordinal),
        ],
        Participants =
        [
            .. roster.Participants
                .Where(participant => To is not null || participant.UserId != FromId)
                .Select(participant => participant with { UserId = IdOf(participant.UserId), InviterUserId = InviterOf(participant) })
                .DistinctBy(participant => participant.UserId, StringComparer.Ordinal),
        ],
    };

    public IConversationSource ApplyTo(IConversationSource source) => source switch
    {
        DtoDialog dialog => dialog with
        {
            Id = new DialogId { Id = IdOf(dialog.Id.Id) },
            Recipient = dialog.Recipient is { } recipient ? UserOf(recipient) : null,
        },
        _ => source,
    };

    private string? InviterOf(DtoChatParticipant participant) =>
        participant.InviterUserId is { } inviter && (To is not null || inviter != FromId) ? IdOf(inviter) : null;

    // The user made one already in the list is in it once; the user taken out leaves it.
    private List<string> IdsOf(List<string> ids) =>
        !ids.Contains(FromId) ? ids
        : To is null ? [.. ids.Where(id => id != FromId)]
        : [.. ids.Select(IdOf).Distinct(StringComparer.Ordinal)];
}
