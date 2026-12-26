namespace MultiMessengerAnalytics.Domain.DataAnalysis.Global;

/// <summary>A sticker pack the owner sent from in one chat, with the pack's most sent sticker there as its cover.</summary>
public sealed record ChatSummaryStickerPack
{
    public long SetId { get; init; }
    public long AccessHash { get; init; }
    public int Count { get; init; }
    public long CoverStickerId { get; init; }
    public string CoverAltEmoji { get; init; } = string.Empty;

    /// <summary>A message of the chat that holds the cover, for the provider to draw it from.</summary>
    public string CoverMessageId { get; init; } = string.Empty;
}
