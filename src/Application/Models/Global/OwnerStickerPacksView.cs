using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

namespace MultiMessengerAnalytics.Application.Models.Global;

/// <param name="CoverPlace">Where the provider reads the cover from: the chat the pack is sent to most.</param>
public sealed record OwnerStickerPackRow(
    long SetId, long AccessHash, long CoverStickerId, string CoverAltEmoji, MessagePlace CoverPlace,
    int Stickers, int Chats, RouteChatCell TopChat, int TopChatStickers);

/// <summary>Over the summaries of both scopes, so the same card reads the same from either.</summary>
public sealed class OwnerStickerPacksView
{
    public OwnerStickerPacksView(IReadOnlyList<ChatSummary> summaries)
    {
        var cells = new SummaryChatCells(summaries);
        var packs = new OwnerStickerPacks(summaries);
        StickersCount = packs.StickersCount;
        Packs =
        [
            .. packs.Packs.Select(pack => new OwnerStickerPackRow(
                pack.SetId, pack.AccessHash, pack.Cover.CoverStickerId, pack.Cover.CoverAltEmoji,
                new MessagePlace(pack.TopChat.Kind.ToConversationKind(), pack.TopChat.DialogId, pack.Cover.CoverMessageId),
                pack.Stickers, pack.Chats, cells.Of(pack.TopChat), pack.TopChatStickers)),
        ];
    }

    public int StickersCount { get; }

    /// <summary>The most sent first.</summary>
    public IReadOnlyList<OwnerStickerPackRow> Packs { get; }
}
