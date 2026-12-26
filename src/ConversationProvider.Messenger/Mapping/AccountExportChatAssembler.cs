using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Reading;

namespace MultiMessengerAnalytics.ConversationProvider.Messenger.Mapping;

/// <summary>Tells what kind of chat a folder of the regular export holds, who is who in it, and turns its messages into
/// the provider's. One assembler reads all the chats of an archive, so what one chat teaches about Meta's lines holds
/// for those after it.</summary>
internal sealed class AccountExportChatAssembler(MessengerDiagnostics diagnostics, MessengerServiceLines lines)
{
    /// <summary>The part of a chat from before it was encrypted end to end; its part from after is in secure storage.</summary>
    public const string CutoverBox = "e2ee_cutover";

    private readonly AccountExportMessageMapper _mapper = new(diagnostics, lines);

    /// <returns><see langword="null"/> for a chat passed over; the reason is counted.</returns>
    /// <remarks>A chat of the cutover box is joined with its part in secure storage, which names a chat with one person
    /// by the partner and a group by its name. The chat with oneself is the owner's in both parts.</remarks>
    public MetaChatRoles? Identify(MetaThread thread)
    {
        if (MetaChatRoles.Of(thread, diagnostics) is not { } roles)
            return null;

        var joins = roles.Shape == ExportChatShape.WithSelf || string.Equals(thread.Box, CutoverBox, StringComparison.Ordinal);
        return joins ? roles with { JoinKey = roles.Title } : roles;
    }

    /// <returns><see langword="null"/> for a chat with no message left once Meta's own lines are dropped, such as a friend
    /// no one wrote to, or with only messages taken back; it is counted, as secure storage counts its own.</returns>
    public MetaChat? Assemble(MetaThread thread, MetaChatRoles roles)
    {
        lines.Learn(thread.OldestFirst);
        var names = MessengerServiceLines.NameFormsOf(thread.Participants);
        var isGroup = roles.Shape == ExportChatShape.Group;
        List<ThreadMessage> kept = [.. thread.OldestFirst.Where(message => !_mapper.Drops(message.Raw, names, isGroup))];
        if (kept.All(message => message.Raw.IsUnsent))
        {
            diagnostics.EmptyChats++;
            return null;
        }

        var ownLineSenders = MetaChatPeople.OwnLineSendersOf(kept.Where(message => !message.Raw.IsUnsent), MessengerServiceLines.IsOwnPlaceholder);
        var people = new MetaChatPeople(thread.Participants, roles, ownLineSenders);
        return MessengerChat.Assemble(
            roles,
            people,
            [.. kept.Select(message => new ChatMessage<RawMessage>(message.SenderName, message.TimestampMs, message.Raw))],
            (message, fromId, messageId) => _mapper.Map(message, fromId, messageId, people.IdOf, isGroup));
    }
}
