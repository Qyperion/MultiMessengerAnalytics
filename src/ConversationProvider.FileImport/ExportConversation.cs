using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Collections.Frozen;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>What is known about a chat only once all of it is read. Exactly one of <see cref="Dialog"/>,
/// <see cref="Chat"/> and <see cref="Channel"/> is set, by <see cref="Kind"/>.</summary>
public sealed record ExportConversation
{
    public required ConversationKind Kind { get; init; }
    public required string Id { get; init; }
    public DtoDialog? Dialog { get; init; }
    public DtoChat? Chat { get; init; }
    public DtoChannel? Channel { get; init; }

    /// <summary>The people who wrote or acted in the chat: those a group's owner is asked to pick themself from.</summary>
    public required IReadOnlyList<DtoUser> Participants { get; init; }

    /// <summary>Of a group whose export lists its members, silent ones included: everyone in it, by the ids
    /// <see cref="Participants"/> use, with what the export tells of each one's place. Null when the export lists
    /// none, and the group's roster is then <see cref="Participants"/>.</summary>
    public DtoChatRoster? Roster { get; init; }

    /// <summary>By user id: the messages each participant wrote; some formats count the service actions they took too.</summary>
    public required IReadOnlyDictionary<string, int> MessagesByParticipant { get; init; }

    public required ExportMessagePatches Patches { get; init; }

    /// <summary>In a part of an export of several files: what tells this chat to be the same chat as one of another
    /// part, compared within a kind; null for a chat that joins none. A chat whose key is the only one of its kind in
    /// each of two parts is one chat, made of the earlier part's messages and the later part's ones after them, so
    /// message ids grow with time across the parts.</summary>
    public string? JoinKey { get; init; }

    /// <summary>For a format whose times carry no zone: the zone they were read in, so that a sign-in joining a
    /// session that shows another one, or the session taking another zone, reads them anew in that one. Null where the
    /// times carry their own.</summary>
    public TimeZoneInfo? ReadInZone { get; init; }

    /// <summary>The file may hold only a stretch of the chat, as an export that takes no more than the latest messages
    /// does. A later file of the chat then takes the place of what is kept only within its own span of time: what is
    /// kept from before its first message and from after its last stays (<see cref="Corpus.ExportChatStretches"/>).</summary>
    public bool IsStretch { get; init; }

    /// <summary>The id the chat's name gives, where the format makes a chat's id from its name but this chat goes under
    /// another — a chat with oneself, under the owner's id: a later file of the chat that cannot tell what chat it is
    /// finds it by this (<see cref="ExportFile.KnownChats"/>). Null where the chat goes under the id its name gives.</summary>
    public string? NameId { get; init; }

    /// <summary>A group the messenger gave a new id as it upgraded it, with the messages from before: a file made before
    /// that holds them under another id, which this one does not name.</summary>
    public bool IsUpgradedGroup { get; init; }

    /// <summary>Of a name that ends as a browser names a second copy of a file, the id the name without that ending
    /// gives: the file may be another one of that chat, which only that chat's messages tell.
    /// Null where the name is the chat's own.</summary>
    public string? CopyOfNameId { get; init; }

    /// <summary>A chat with one person, which the person is listed under: no corrections, no join key, no zone.</summary>
    /// <param name="data">What the chat's messages carry, where the provider's chats differ by source.</param>
    public static ExportConversation Private(
        string id, DtoUser? partner, IReadOnlyList<DtoUser> participants, IReadOnlyDictionary<string, int> messagesByParticipant,
        ExportChatEnd end, ProviderData? data = null) => new()
        {
            Kind = ConversationKind.Private,
            Id = id,
            Dialog = new DtoDialog
            {
                Id = new DialogId { Id = id },
                Recipient = partner,
                MessagesCount = end.Messages,
                LastMessageId = end.LastMessageId,
                LastMessageDate = end.LastMessageDate,
                Data = data,
            },
            Participants = participants,
            MessagesByParticipant = messagesByParticipant,
            Patches = ExportMessagePatches.None,
        };

    /// <summary>A group: no corrections, no roster beyond <paramref name="participants"/>, no join key, no zone.</summary>
    /// <param name="data">What the chat's messages carry, where the provider's chats differ by source.</param>
    public static ExportConversation Group(
        string id, string title, int membersCount, IReadOnlyList<DtoUser> participants, IReadOnlyDictionary<string, int> messagesByParticipant,
        ExportChatEnd end, ProviderData? data = null) => new()
        {
            Kind = ConversationKind.Group,
            Id = id,
            Chat = new DtoChat
            {
                Id = id,
                Title = title,
                MembersCount = membersCount,
                MessagesCount = end.Messages,
                LastMessageId = end.LastMessageId,
                LastMessageDate = end.LastMessageDate,
                Data = data,
            },
            Participants = participants,
            MessagesByParticipant = messagesByParticipant,
            Patches = ExportMessagePatches.None,
        };
}

/// <summary>How many rows a chat holds, service messages included, and which of them is the last.</summary>
public readonly record struct ExportChatEnd(int Messages, string? LastMessageId, DateTime? LastMessageDate)
{
    /// <param name="messages">Oldest first.</param>
    public static ExportChatEnd Of(IReadOnlyList<DtoMessage> messages) =>
        messages is [.., var last] ? new(messages.Count, last.MessageId, last.Date) : new(0, null, null);
}

/// <summary>Corrections to messages already handed over, known only at the chat's end: a pin is recorded after the
/// message it pins, and a membership action names its members by display names that resolve to ids only against
/// everyone who appears in the chat.</summary>
public sealed class ExportMessagePatches
{
    public ExportMessagePatches(
        IReadOnlySet<string> pinnedMessageIds, IReadOnlyDictionary<string, IReadOnlyList<string>> affectedUserIds)
    {
        PinnedMessageIds = pinnedMessageIds;
        AffectedUserIds = affectedUserIds;
    }

    /// <summary>For a chat whose every message is known in full as it is handed over.</summary>
    public static ExportMessagePatches None { get; } =
        new(FrozenSet<string>.Empty, FrozenDictionary<string, IReadOnlyList<string>>.Empty);

    /// <summary>Messages that were pinned at some point; the export keeps no record of unpinning.</summary>
    public IReadOnlySet<string> PinnedMessageIds { get; }

    /// <summary>By the id of the membership message.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> AffectedUserIds { get; }

    public IEnumerable<string> MessageIds => PinnedMessageIds.Concat(AffectedUserIds.Keys).Distinct(StringComparer.Ordinal);

    /// <returns><see langword="true"/> when the message changed.</returns>
    public bool ApplyTo(DtoMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var changed = false;
        if (!message.IsPinned && PinnedMessageIds.Contains(message.MessageId))
        {
            message.IsPinned = true;
            changed = true;
        }

        if (message.ServiceAction is { } action && AffectedUserIds.TryGetValue(message.MessageId, out var userIds))
        {
            action.AffectedUserIds = [.. userIds];
            changed = true;
        }

        return changed;
    }
}
