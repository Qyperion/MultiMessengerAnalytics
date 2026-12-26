using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

using Serilog;

using System.Collections.Concurrent;

using TL;

using WTelegram;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

/// <param name="MessagesCount">Nothing is written in it any more, so the count is asked for once.</param>
internal sealed record OldChat(long Id, int MessagesCount)
{
    public InputPeerChat Peer => new(Id);

    /// <summary>How many messages the supergroup itself holds up to an anchor, by the anchor.</summary>
    public ConcurrentDictionary<int, int> SupergroupCounts { get; } = new();
}

/// <summary>What Telegram tells of a supergroup only when asked about it alone. Asked once per connection, so a list read
/// again after a FLOOD_WAIT goes on from where it stopped.</summary>
internal sealed class WTelegramSupergroups(Client client, WTelegramPeerCache peers)
{
    private readonly ConcurrentDictionary<long, Details> _details = new();
    private readonly ConcurrentDictionary<long, OldChat?> _oldChats = new();

    /// <summary>The list says of some supergroups not how many are in them, and the size decides which the app
    /// takes.</summary>
    public async Task FillMissingSizesAsync(Messages_Dialogs dialogs, CancellationToken token)
    {
        foreach (var peer in dialogs.dialogs.Select(dialog => dialog.Peer).OfType<PeerChannel>())
        {
            if (!dialogs.chats.TryGetValue(peer.channel_id, out var chat) || chat is not Channel { IsPeopleSupergroup: true, participants_count: 0 } supergroup)
                continue;

            token.ThrowIfCancellationRequested();
            supergroup.participants_count =
                (await DetailsOfAsync(new InputPeerChannel(supergroup.id, supergroup.access_hash)).ConfigureAwait(false)).MembersCount;
        }
    }

    /// <summary>The basic group the supergroup grew out of.</summary>
    /// <returns>Null for a supergroup that was one from the start, and for one whose old chat the account cannot
    /// read.</returns>
    public async Task<OldChat?> OldChatOfAsync(InputPeerChannel supergroup)
    {
        if (_oldChats.TryGetValue(supergroup.channel_id, out var known))
            return known;

        var details = await DetailsOfAsync(supergroup).ConfigureAwait(false);

        // A supergroup does not always name the chat it left behind, while that chat names it, and is not listed for it.
        var oldChatId = details.OldChatId > 0 ? details.OldChatId : peers.TryGetFormerChatOf(supergroup.channel_id)?.id;
        if (oldChatId is not { } id)
            return null; // Not kept: the list with the chat may come later.

        return _oldChats[supergroup.channel_id] = await AnswerOrRefusalAsync(async () =>
        {
            var newest = await client.Messages_GetHistory(new InputPeerChat(id), limit: 1).ConfigureAwait(false);
            return new OldChat(id, newest.Count);
        }, supergroup.channel_id).ConfigureAwait(false);
    }

    private async Task<Details> DetailsOfAsync(InputPeerChannel supergroup)
    {
        if (_details.TryGetValue(supergroup.channel_id, out var known))
            return known;

        var details = await AnswerOrRefusalAsync(async () =>
        {
            var answer = await client.Channels_GetFullChannel(supergroup).ConfigureAwait(false);
            peers.Remember(answer);
            return answer.full_chat is ChannelFull full ? new Details(full.participants_count, full.migrated_from_chat_id) : null;
        }, supergroup.channel_id).ConfigureAwait(false);

        return _details[supergroup.channel_id] = details ?? new Details(MembersCount: 0, OldChatId: 0);
    }

    // Telegram's own refusal is an answer: the account was banned, or joined only after the group was upgraded.
    private static async Task<T?> AnswerOrRefusalAsync<T>(Func<Task<T?>> ask, long supergroupId)
        where T : class
    {
        try
        {
            return await ask().ConfigureAwait(false);
        }
        catch (RpcException refusal) when (refusal.Code is 400 or 403)
        {
            Log.Information("Telegram refused to tell about supergroup {ChannelId}: {Reason}", supergroupId, refusal.Message);
            return null;
        }
    }

    private sealed record Details(int MembersCount, long OldChatId);
}
