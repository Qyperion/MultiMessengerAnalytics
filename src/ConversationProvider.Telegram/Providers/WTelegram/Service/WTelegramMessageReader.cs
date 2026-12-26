using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

using System.Globalization;

using TL;

using WTelegram;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

internal sealed class WTelegramMessageReader(Client client, WTelegramPeerCache peers, WTelegramSupergroups supergroups)
{
    // One page covers every member of a group the app analyzes; the page cap guards against a bad next_offset.
    private const int ReactionListPageSize = 100;
    private const int MaxReactionListPages = 5;

    public async Task<IReadOnlyCollection<DtoMessage>> GetHistoryPage(DtoInputPeer inputPeer, string? lastMessageId, int offset, int minId, CancellationToken token)
    {
        int? lastId = int.TryParse(lastMessageId, CultureInfo.InvariantCulture, out var parsedId) ? parsedId : null;
        var peer = inputPeer.ToInputPeer();
        var oldChat = await OldChatOfAsync(inputPeer).ConfigureAwait(false);

        return await UpgradedGroupHistory.ReadPageAsync(
            lastId, offset, minId,
            request => ReadHistoryAsync(peer, request, token),
            oldChat is null ? null : request => ReadHistoryAsync(oldChat.Peer, request, token),
            oldChat?.SupergroupCounts ?? []).ConfigureAwait(false);
    }

    private async Task<HistoryPart> ReadHistoryAsync(InputPeer? peer, HistoryRequest request, CancellationToken token)
    {
        // A page of an upgraded group takes up to three requests, and the client gives none of them up midway.
        token.ThrowIfCancellationRequested();

        // Counted from the newest message, add_offset would shift with every message arriving mid-download, and the
        // pages would skip the oldest ones; the id anchor holds the windows in place.
        var belowId = request.AnchorId > 0 ? request.AnchorId + 1 : 0;
        var received = await client.Messages_GetHistory(
            peer: peer,
            offset_id: belowId,
            offset_date: default,
            add_offset: request.Offset,
            limit: request.Limit,
            max_id: belowId,
            min_id: request.MinId,
            hash: 0).ConfigureAwait(false);

        peers.Remember(received);
        var mapped = received.ToDto(client.User?.id ?? 0);
        return new HistoryPart([.. mapped.Messages], received.Messages.Length, mapped.Count);
    }

    private async Task<OldChat?> OldChatOfAsync(DtoInputPeer inputPeer) =>
        inputPeer.PeerType == DtoInputPeerType.Supergroup && inputPeer.ToInputPeer() is InputPeerChannel supergroup
            ? await supergroups.OldChatOfAsync(supergroup).ConfigureAwait(false)
            : null;

    /// <summary>Where Telegram keeps a message of the chat: one from before a group became a supergroup is in the old
    /// chat, under its own id there. Null for an id that is not Telegram's.</summary>
    private async Task<(InputPeer Peer, int Id)?> LocateAsync(DtoInputPeer inputPeer, string messageId)
    {
        if (!int.TryParse(messageId, CultureInfo.InvariantCulture, out var id) || inputPeer.ToInputPeer() is not { } peer)
            return null;

        if (!UpgradedGroupHistory.IsOfOldChat(id))
            return (peer, id);

        return await OldChatOfAsync(inputPeer).ConfigureAwait(false) is { } oldChat
            ? (oldChat.Peer, UpgradedGroupHistory.ToOldChatId(id))
            : null;
    }

    /// <summary>Read anew for its attachment: a file reference expires, and the cached message has none anyway.</summary>
    public async Task<Message?> GetMessage(DtoInputPeer inputPeer, string messageId)
    {
        if (await LocateAsync(inputPeer, messageId).ConfigureAwait(false) is not var (peer, id))
            return null;

        var messages = await client.GetMessages(peer, new InputMessageID { id = id }).ConfigureAwait(false);
        peers.Remember(messages);
        return messages.Messages.OfType<Message>().FirstOrDefault();
    }

    public async Task<IReadOnlyList<DtoMessageReactor>> GetMessageReactors(DtoInputPeer inputPeer, string messageId, CancellationToken token)
    {
        if (await LocateAsync(inputPeer, messageId).ConfigureAwait(false) is not var (peer, id))
            return [];

        var reactors = new List<DtoMessageReactor>();
        string? offset = null;
        for (var page = 0; page < MaxReactionListPages; page++)
        {
            token.ThrowIfCancellationRequested();
            var list = await client.Messages_GetMessageReactionsList(peer, id, limit: ReactionListPageSize, reaction: null, offset: offset).ConfigureAwait(false);
            if (list?.reactions is not { Length: > 0 })
                break;

            reactors.AddRange(ReactionListMapping.MapReactors(list.reactions));

            if (string.IsNullOrEmpty(list.next_offset))
                break;
            offset = list.next_offset;
        }

        return reactors;
    }

    public async Task<IReadOnlyList<DtoMessageCounters>> GetMessageCounters(DtoInputPeer inputPeer, IReadOnlyList<string> messageIds, CancellationToken token)
    {
        if (messageIds is not { Count: > 0 })
            return [];

        // The result aligns with the ids by position, so the string ids stay in lockstep with the parsed ones.
        var stringIds = new List<string>(messageIds.Count);
        var numericIds = new List<int>(messageIds.Count);
        foreach (var messageId in messageIds)
        {
            if (int.TryParse(messageId, CultureInfo.InvariantCulture, out var id))
            {
                stringIds.Add(messageId);
                numericIds.Add(id);
            }
        }

        if (numericIds.Count == 0)
            return [];

        token.ThrowIfCancellationRequested();
        var tlInputPeer = inputPeer.ToInputPeer();
        // increment: false, or re-opening a channel would inflate the very counts it reports.
        var result = await client.Messages_GetMessagesViews(tlInputPeer, [.. numericIds], increment: false).ConfigureAwait(false);
        return MessageViewsMapping.Map(stringIds, result.views);
    }

    public async Task<IReadOnlyList<DtoUser>> GetMessageAuthors(DtoInputPeer inputPeer, IReadOnlyList<DtoMessageAuthor> authors, CancellationToken token)
    {
        var isSupergroup = inputPeer.PeerType == DtoInputPeerType.Supergroup;
        if (isSupergroup)
            await LearnChannelAuthorsAsync(inputPeer, authors).ConfigureAwait(false);

        var named = new List<DtoUser>();
        var inputUsers = new List<InputUserBase>();
        foreach (var author in authors)
        {
            // In a supergroup an admin may write as the group itself, and anyone as a channel of theirs.
            if (isSupergroup && TryGetChannelAuthor(author) is { } channel)
                named.Add(channel.ToAuthor());
            else if (await LocateAsync(inputPeer, author.MessageId).ConfigureAwait(false) is var (peer, messageId)
                && MessageAuthorMapping.ToInputUser(peer, messageId, author.UserId) is { } inputUser)
                inputUsers.Add(inputUser);
        }

        if (inputUsers.Count == 0)
            return named;

        token.ThrowIfCancellationRequested();
        var users = await client.Users_GetUsers([.. inputUsers]).ConfigureAwait(false);
        return [.. named, .. MessageAuthorMapping.Named(users)];
    }

    // Telegram names a channel only beside a message it wrote, and the messages themselves may all have come from the cache.
    private async Task LearnChannelAuthorsAsync(DtoInputPeer inputPeer, IReadOnlyList<DtoMessageAuthor> authors)
    {
        InputMessage[] messages = [.. authors
            .Where(author => TryGetChannelAuthor(author) is null)
            .Select(author => int.TryParse(author.MessageId, CultureInfo.InvariantCulture, out var id) ? id : 0)
            // The old chat of an upgraded group knows no channels.
            .Where(id => id > 0)
            .Select(id => new InputMessageID { id = id })];
        if (messages.Length > 0)
            peers.Remember(await client.GetMessages(inputPeer.ToInputPeer(), messages).ConfigureAwait(false));
    }

    private Channel? TryGetChannelAuthor(DtoMessageAuthor author) =>
        long.TryParse(author.UserId, CultureInfo.InvariantCulture, out var id) ? peers.TryGetChat(id) as Channel : null;

    public async Task<DtoMessagesContainer> GetLastMessageContainer(DtoInputPeer inputPeer, CancellationToken token)
    {
        var newestAlone = new HistoryRequest(AnchorId: 0, Offset: 0, Limit: 1, MinId: 0);
        var own = await ReadHistoryAsync(inputPeer.ToInputPeer(), newestAlone, token).ConfigureAwait(false);
        if (await OldChatOfAsync(inputPeer).ConfigureAwait(false) is not { } oldChat)
            return new DtoMessagesContainer { Count = own.TotalCount, Messages = own.Messages };

        // A supergroup whose own history is cleared has its newest message in the old chat.
        var newest = own.TotalCount > 0
            ? own.Messages
            : [.. (await ReadHistoryAsync(oldChat.Peer, newestAlone, token).ConfigureAwait(false)).Messages.Select(UpgradedGroupHistory.Shifted)];
        return new DtoMessagesContainer { Count = own.TotalCount + oldChat.MessagesCount, Messages = newest };
    }
}
