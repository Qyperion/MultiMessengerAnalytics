using MultiMessengerAnalytics.ConversationProvider.Models.Base;

using TL;

using WTelegram;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

internal sealed class WTelegramStickerReader(Client client, WTelegramMessageReader messages)
{
    private const int MaxPreviewSide = 320;
    private const string StaticStickerMimeType = "image/webp";

    public async Task<byte[]?> GetPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token)
    {
        var message = await messages.GetMessage(inputPeer, messageId).ConfigureAwait(false);
        if (message is not { media: MessageMediaDocument { document: Document document } })
            return null;

        token.ThrowIfCancellationRequested();
        if (PreviewOf(document) is { } cached)
            return cached.bytes;

        using var stream = new MemoryStream();
        if (LargestThumbnailOf(document) is { } thumbnail)
            await client.DownloadFileAsync(document, stream, thumbnail).ConfigureAwait(false);
        else if (document.mime_type == StaticStickerMimeType)
            await client.DownloadFileAsync(document, stream).ConfigureAwait(false);

        return stream.Length > 0 ? stream.ToArray() : null;
    }

    public async Task<string?> GetSetTitle(long setId, long accessHash)
    {
        var set = await client.Messages_GetStickerSet(new InputStickerSetID { id = setId, access_hash = accessHash }).ConfigureAwait(false);
        return set?.set?.title;
    }

    private static PhotoCachedSize? PreviewOf(Document document) =>
        document.thumbs?.OfType<PhotoCachedSize>().Where(Fits).MaxBy(size => size.w * size.h);

    private static PhotoSize? LargestThumbnailOf(Document document) =>
        document.thumbs?.OfType<PhotoSize>().Where(Fits).MaxBy(size => size.w * size.h);

    private static bool Fits(PhotoSizeBase size) => Math.Max(size.Width, size.Height) <= MaxPreviewSide;
}
