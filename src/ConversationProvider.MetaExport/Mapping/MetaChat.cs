using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;

using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

/// <param name="Title">The group's name; for a chat with one person, the partner's; for the chat with oneself, the
/// owner's.</param>
/// <param name="OwnerName">Whose account it is, as far as this chat alone tells: the one who is not the partner of a
/// chat with one person, or the only participant of a chat with oneself.</param>
/// <param name="ConversationId">For a chat with oneself, the owner's id.</param>
/// <param name="JoinKey">What tells this chat to be the same chat as one of another part of the export.</param>
internal sealed record MetaChatRoles(
    ExportChatShape Shape, string ConversationId, string Title, string? PartnerName, string? OwnerName, string? JoinKey = null)
{
    /// <summary>Who is who in a chat of the regular export: the folder's id is the chat's.</summary>
    /// <returns><see langword="null"/> for a chat passed over; the reason is counted.</returns>
    public static MetaChatRoles? Of(MetaThread thread, MetaDiagnostics diagnostics)
    {
        if (thread.Participants.Count == 0 || ArchivePaths.ChatIdOf(thread.Folder) is not { } folderId)
        {
            diagnostics.SkippedUnknownChats++;
            return null;
        }

        if (thread.IsJoinable || thread.Participants.Count > 2)
        {
            if (thread.Participants.Count <= ProviderLimits.MaxGroupMembers)
                return new MetaChatRoles(ExportChatShape.Group, folderId, thread.Title, PartnerName: null, OwnerName: null);

            diagnostics.SkippedLargeGroups++;
            return null;
        }

        if (thread.Participants.Count == 1)
        {
            var ownerName = thread.Participants[0];
            return new MetaChatRoles(ExportChatShape.WithSelf, MetaPeople.IdOf(ownerName), ownerName, PartnerName: null, ownerName);
        }

        // The title of a chat with one person is the partner's name; when it names both or neither, nothing tells who
        // the partner is.
        if (thread.Participants.Count(name => string.Equals(name, thread.Title, StringComparison.Ordinal)) != 1)
        {
            diagnostics.SkippedUnclearChats++;
            return null;
        }

        var owner = thread.Participants.First(name => !string.Equals(name, thread.Title, StringComparison.Ordinal));
        return new MetaChatRoles(ExportChatShape.WithOnePerson, folderId, thread.Title, thread.Title, owner);
    }
}

internal sealed record MetaChat(MetaChatRoles Roles, ExportConversation Conversation, IReadOnlyList<DtoMessage> Messages)
{
    public DateTime? LastMessageDate => Messages.Count > 0 ? Messages[^1].Date : null;

    /// <summary>The chat its people and its messages make, once every message is made.</summary>
    public static MetaChat Of(MetaChatRoles roles, MetaChatPeople people, MetaChatMessages messages)
    {
        var end = ExportChatEnd.Of(messages.Messages);
        var conversation = roles.Shape == ExportChatShape.Group
            ? ExportConversation.Group(roles.ConversationId, roles.Title, people.Users.Count, people.Users, messages.ByParticipant, end)
            : ExportConversation.Private(
                roles.ConversationId, people.Users.First(user => user.Id.Id == roles.ConversationId), people.Users, messages.ByParticipant, end);
        return new MetaChat(roles, conversation with { JoinKey = roles.JoinKey }, messages.Messages);
    }
}

/// <summary>A chat's messages as they are made, oldest first, and how many of them each participant wrote.</summary>
internal sealed class MetaChatMessages(int capacity)
{
    private readonly ExportMessageIds _ids = new();

    public List<DtoMessage> Messages { get; } = new(capacity);

    public Dictionary<string, int> ByParticipant { get; } = new(StringComparer.Ordinal);

    // The export has no message ids; the join of the parts expects them to grow with time as well.
    public string NextIdAt(long timestampMs) => _ids.Next(timestampMs).ToString(CultureInfo.InvariantCulture);

    public void Add(DtoMessage message)
    {
        Messages.Add(message);
        ByParticipant[message.FromId] = ByParticipant.GetValueOrDefault(message.FromId) + 1;
    }

    /// <summary>A group's event or the trace of a message taken back for everyone, which the picker of who the user is
    /// leaves out of the members' messages it counts.</summary>
    public void AddEvent(DtoMessage serviceLine) => Messages.Add(serviceLine);
}
