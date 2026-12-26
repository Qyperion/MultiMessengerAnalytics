using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;

namespace MultiMessengerAnalytics.ConversationProvider.Instagram.Mapping;

/// <summary>Turns the messages of a chat into the provider's. One assembler reads all the chats of an archive, so what
/// one chat teaches about Meta's lines holds for those after it.</summary>
internal sealed class InstagramChatAssembler(MetaDiagnostics diagnostics, AttachmentPlaceholders placeholders)
{
    private readonly InstagramMessageMapper _mapper = new(diagnostics, placeholders);

    /// <returns><see langword="null"/> for a chat with no message of a person, such as one of nothing but reaction notices,
    /// messages taken back or a group's joins and leaves; it is counted.</returns>
    public MetaChat? Assemble(MetaThread thread, MetaChatRoles roles)
    {
        placeholders.Learn(thread.OldestFirst);
        var isGroup = roles.Shape == ExportChatShape.Group;
        var calls = new InstagramCalls(thread.OldestFirst, isGroup);
        List<ThreadMessage> kept = [.. thread.OldestFirst.Where(message => !_mapper.Drops(message, calls, isGroup))];
        if (kept.All(message => message.Raw.IsUnsent || (isGroup && MemberLineOf(message.Raw) is not null)))
        {
            diagnostics.EmptyChats++;
            return null;
        }

        var ownLineSenders = MetaChatPeople.OwnLineSendersOf(
            kept.Where(message => !message.Raw.IsUnsent), isGroup ? placeholders.IsOwn : placeholders.IsOwnOfTwo);
        var people = new MetaChatPeople(thread.Participants, roles, ownLineSenders);

        // A group's owner comes only from its own lines: the chats read before it and the profile may name someone other
        // than the owner the whole archive settles on, which the import puts in place of the stand-in.
        var ownerName = roles.OwnerName ?? (ownLineSenders.Count == 1 ? ownLineSenders.Single() : null);
        var messages = MapMessages(kept, people, calls, isGroup ? ownerName : null, isGroup);
        return MetaChat.Of(roles, people, messages);
    }

    private MetaChatMessages MapMessages(List<ThreadMessage> kept, MetaChatPeople people, InstagramCalls calls, string? ownerName, bool isGroup)
    {
        var messages = new MetaChatMessages(kept.Count);
        foreach (var message in kept)
        {
            if (message.Raw.IsUnsent)
            {
                diagnostics.UnsentMessages++;
                messages.AddEvent(ExportMessages.Unsent(
                    messages.NextIdAt(message.TimestampMs), MetaMessages.DateOf(message.TimestampMs), people.IdOf(message.SenderName)));
                continue;
            }

            DtoServiceAction? action = null;
            if (isGroup && MemberLineOf(message.Raw) is { } line)
            {
                action = ActionOf(line, message, people, ownerName);
                if (action is null)
                {
                    diagnostics.ServiceLines++;
                    continue;
                }
            }

            var messageId = messages.NextIdAt(message.TimestampMs);

            // The group's own picker of who the user is counts the members' messages, which an event is none of.
            if (action is not null)
            {
                messages.AddEvent(ExportMessages.Event(messageId, MetaMessages.DateOf(message.TimestampMs), action));
                continue;
            }

            var fromId = people.IdOf(message.SenderName);
            messages.Add(_mapper.Map(message, fromId, messageId, people.IdOf, calls));
        }

        return messages;
    }

    private static InstagramMemberLine? MemberLineOf(RawMessage message) =>
        message is { HasAttachment: false, Content: { } content } ? InstagramMemberEvents.LineOf(content) : null;

    /// <param name="ownerName">Null for a group that does not tell who the owner is, whose "you" is then the stand-in
    /// the import puts the owner in place of once the archive tells the owner.</param>
    /// <returns>Null for a line that names no one.</returns>
    private static DtoServiceAction? ActionOf(InstagramMemberLine line, ThreadMessage message, MetaChatPeople people, string? ownerName)
    {
        if (line.Type == DtoMembershipEventType.TitleChanged)
            return new DtoServiceAction { Type = line.Type, ActorUserId = people.IdOfNamed(message.SenderName), NewTitle = line.NewTitle };

        // A leave is its author's own.
        IEnumerable<string> named = line.Type == DtoMembershipEventType.Left && line.Members.Count == 0 && !line.NamesTheOwner
            ? [message.SenderName]
            : line.Members;
        List<string> members = [.. named.Select(people.IdOfNamed)];
        if (line.NamesTheOwner)
            members.Add(ownerName is not null ? people.IdOfNamed(ownerName) : people.IdOfOwnerPlaceholder());

        members = [.. members.Distinct(StringComparer.Ordinal)];
        return members.Count == 0
            ? null
            : new DtoServiceAction { Type = line.Type, AffectedUserIds = members, ActorUserId = people.IdOfNamed(message.SenderName) };
    }
}
