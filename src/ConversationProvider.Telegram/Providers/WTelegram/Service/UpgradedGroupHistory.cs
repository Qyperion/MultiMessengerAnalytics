using MultiMessengerAnalytics.ConversationProvider.Models.Base;

using System.Collections.Concurrent;
using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

/// <param name="AnchorId">Only messages up to this id; 0 for all.</param>
/// <param name="Offset">Messages passed over, down from the newest of those.</param>
/// <param name="MinId">Only messages above this id; 0 for all.</param>
internal readonly record struct HistoryRequest(int AnchorId, int Offset, int Limit, int MinId);

/// <param name="ReceivedCount">With the placeholders of messages the account cannot see, which are not among
/// <paramref name="Messages"/>.</param>
/// <param name="TotalCount">Of the whole chat, whatever was asked for.</param>
internal sealed record HistoryPart(IReadOnlyList<DtoMessage> Messages, int ReceivedCount, int TotalCount);

/// <summary>A group that became a supergroup left its messages in the old chat, under ids of their own. Here the two read
/// as one chat: the old messages below the supergroup's, their ids moved below zero.</summary>
internal static class UpgradedGroupHistory
{
    // The shift Telegram Desktop exports such a history with, so a message has one id in a live account and in an export.
    private const int IdShift = 1_000_000_000;

    public static bool IsOfOldChat(int messageId) => messageId < 0;

    public static int ToOldChatId(int messageId) => messageId + IdShift;

    /// <summary>The page <see cref="IDataProvider.GetRequestedMessages"/> describes: every page but the last is full, the one
    /// the two chats meet in too.</summary>
    /// <param name="readOldChat">Null when the supergroup grew out of no group the account can read.</param>
    /// <param name="ownCounts">How many messages the supergroup itself holds up to each anchor, kept between the pages: past
    /// them the old chat alone is asked. The page the two chats meet in counts anew, so a deletion since does no harm.</param>
    public static async Task<IReadOnlyList<DtoMessage>> ReadPageAsync(
        int? lastMessageId, int offset, int minId,
        Func<HistoryRequest, Task<HistoryPart>> readSupergroup, Func<HistoryRequest, Task<HistoryPart>>? readOldChat,
        ConcurrentDictionary<int, int> ownCounts)
    {
        const int pageSize = ProviderLimits.MessagePageSize;

        // A supergroup whose own history is cleared has its newest message in the old chat.
        var isWithinOldChat = lastMessageId is { } lastId && IsOfOldChat(lastId);
        var anchorId = isWithinOldChat ? 0 : lastMessageId ?? 0;
        var isCounted = ownCounts.TryGetValue(anchorId, out var ownCount);
        var isPastOwn = isWithinOldChat || (isCounted && minId <= 0 && offset >= ownCount);
        var own = isPastOwn
            ? new HistoryPart([], 0, 0)
            : await readSupergroup(new HistoryRequest(anchorId, offset, pageSize, Math.Max(minId, 0))).ConfigureAwait(false);
        if (readOldChat is null || own.ReceivedCount >= pageSize || minId > 0)
            return own.Messages;

        if (!isPastOwn)
        {
            ownCount = own.ReceivedCount > 0
                ? offset + own.ReceivedCount
                : await OwnCountUpToAsync(anchorId, own.TotalCount, readSupergroup).ConfigureAwait(false);

            // Without an anchor every message that arrives changes the count.
            if (anchorId > 0)
                ownCounts[anchorId] = ownCount;
        }

        var old = await readOldChat(new HistoryRequest(
            isWithinOldChat ? ToOldChatId(lastMessageId!.Value) : 0,
            Math.Max(offset - ownCount, 0),
            pageSize - own.ReceivedCount,
            minId < 0 ? ToOldChatId(minId) : 0)).ConfigureAwait(false);

        return [.. own.Messages, .. old.Messages.Select(Shifted)];
    }

    /// <summary>Gives a message of the old chat, and those it points at, the ids they have in the joined history.</summary>
    public static DtoMessage Shifted(DtoMessage message)
    {
        message.MessageId = ShiftedId(message.MessageId);
        if (message.ReplyToMessageId is { Length: > 0 } repliedId)
            message.ReplyToMessageId = ShiftedId(repliedId);
        if (message.ServiceEvent is { TargetMessageId: { Length: > 0 } targetId } serviceEvent)
            serviceEvent.TargetMessageId = ShiftedId(targetId);
        return message;
    }

    // The count is the whole chat's, so what was written after the anchor comes off it.
    private static async Task<int> OwnCountUpToAsync(int anchorId, int totalCount, Func<HistoryRequest, Task<HistoryPart>> readSupergroup)
    {
        if (anchorId == 0)
            return totalCount;

        var newer = 0;
        HistoryPart page;
        do
        {
            page = await readSupergroup(new HistoryRequest(0, newer, ProviderLimits.MessagePageSize, anchorId)).ConfigureAwait(false);
            newer += page.ReceivedCount;
        }
        while (page.ReceivedCount >= ProviderLimits.MessagePageSize);

        return totalCount - newer;
    }

    private static string ShiftedId(string messageId) =>
        int.TryParse(messageId, CultureInfo.InvariantCulture, out var id)
            ? (id - IdShift).ToString(CultureInfo.InvariantCulture)
            : messageId;
}
