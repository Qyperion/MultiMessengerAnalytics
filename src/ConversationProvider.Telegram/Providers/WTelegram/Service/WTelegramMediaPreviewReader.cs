using MultiMessengerAnalytics.ConversationProvider.Models.Base;

using TL;

using WTelegram;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

/// <summary>The scaled copy Telegram keeps of a message's photo, or the thumbnail of its video, GIF or round video.</summary>
internal sealed class WTelegramMediaPreviewReader(Client client, WTelegramMessageReader messages)
{
    // Telegram's "m" size: enough for a row of a table at a fraction of the full photo.
    private const int MaxPreviewSide = 320;

    public async Task<byte[]?> GetPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token)
    {
        var message = await messages.GetMessage(inputPeer, messageId).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();

        using var stream = new MemoryStream();
        switch (message?.media)
        {
            case MessageMediaPhoto { photo: Photo photo } when LargestFitting(photo.sizes) is { } size:
                await client.DownloadFileAsync(photo, stream, size).ConfigureAwait(false);
                break;
            case MessageMediaDocument { document: Document document } when LargestFitting(document.thumbs) is { } thumbnail:
                await client.DownloadFileAsync(document, stream, thumbnail).ConfigureAwait(false);
                break;
            default:
                return null;
        }

        return stream.Length > 0 ? stream.ToArray() : null;
    }

    private static PhotoSize? LargestFitting(IEnumerable<PhotoSizeBase>? sizes) =>
        sizes?.OfType<PhotoSize>().Where(size => Math.Max(size.w, size.h) <= MaxPreviewSide).MaxBy(size => size.w * size.h);
}
