using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Models;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;

using Serilog;

using System.Globalization;

using TL;

using WTelegram;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

internal sealed class WTelegramPhotoDownloader(Client client, WTelegramPeerCache peers)
{
    // Some peers' full-size photos are never served: every upload.getFile returns a short FLOOD_WAIT indefinitely
    // (FloodRetryThreshold=0 surfaces it), so one photo gets a time budget, then the inline thumbnail.
    private static readonly TimeSpan PhotoDownloadBudget = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan MaxFloodDelay = TimeSpan.FromSeconds(15);

    public Task<byte[]?> GetUserPhotoBytes(DtoUser? user, CancellationToken token)
    {
        if (user?.Photo?.PhotoLocation is not WTelegramPhotoLocation { ProfilePhoto: { } profilePhoto } photoLocation)
            return Task.FromResult<byte[]?>(null);

        var inputFileLocation = new InputPeerPhotoFileLocation
        {
            peer = new InputPeerUser(photoLocation.UserId, photoLocation.AccessHash),
            photo_id = profilePhoto.photo_id,
        };

        return DownloadPhotoAsync(inputFileLocation, profilePhoto.stripped_thumb, string.Create(CultureInfo.InvariantCulture, $"user {photoLocation.UserId}"), token);
    }

    public async Task<byte[]?> GetChatPhotoBytes(DtoChat? chat, CancellationToken token)
    {
        if (chat?.Id is null || !long.TryParse(chat.Id, CultureInfo.InvariantCulture, out var chatId))
            return null;

        if (chat.AccessHash is { } accessHash)
            return await GetChannelPhotoBytes(chatId, accessHash, chat.Photo, token).ConfigureAwait(false);

        return await ResolveChatPhotoAsync<Chat>(chat.Photo, chatId, () => client.Messages_GetFullChat(chatId), token).ConfigureAwait(false) is { } photo
            ? await DownloadChatPhotoAsync(new InputPeerChat(chatId), photo, string.Create(CultureInfo.InvariantCulture, $"chat {chatId}"), token).ConfigureAwait(false)
            : null;
    }

    public async Task<byte[]?> GetChannelPhotoBytes(DtoChannel? channel, CancellationToken token) =>
        channel?.Id is { } id && long.TryParse(id, CultureInfo.InvariantCulture, out var channelId)
            ? await GetChannelPhotoBytes(channelId, channel.AccessHash, channel.Photo, token).ConfigureAwait(false)
            : null;

    private async Task<byte[]?> GetChannelPhotoBytes(long channelId, string channelAccessHash, DtoPhoto? listedPhoto, CancellationToken token)
    {
        if (!long.TryParse(channelAccessHash, CultureInfo.InvariantCulture, out var accessHash))
            return null;

        var inputChannel = new InputChannel(channelId, accessHash);
        return await ResolveChatPhotoAsync<Channel>(listedPhoto, channelId, () => client.Channels_GetFullChannel(inputChannel), token).ConfigureAwait(false) is { } photo
            ? await DownloadChatPhotoAsync(new InputPeerChannel(channelId, accessHash), photo, string.Create(CultureInfo.InvariantCulture, $"channel {channelId}"), token).ConfigureAwait(false)
            : null;
    }

    // A conversation list restored from cache has no photo location (it is not serialized), so it is re-resolved.
    private async Task<ChatPhoto?> ResolveChatPhotoAsync<TChat>(
        DtoPhoto? listedPhoto, long chatId, Func<Task<Messages_ChatFull>> getFullChat, CancellationToken token)
        where TChat : ChatBase
    {
        if (listedPhoto?.PhotoLocation is WTelegramChatPhotoLocation { Photo: { } located })
            return located;

        if (peers.TryGetChat(chatId) is TChat { Photo: { } cachedPhoto })
            return cachedPhoto;

        token.ThrowIfCancellationRequested();
        var fullChat = await getFullChat().ConfigureAwait(false);
        peers.Remember(fullChat);
        return fullChat.chats.TryGetValue(chatId, out var resolved) && resolved is TChat { Photo: { } resolvedPhoto }
            ? resolvedPhoto
            : null;
    }

    private Task<byte[]?> DownloadChatPhotoAsync(InputPeer peer, ChatPhoto photo, string subject, CancellationToken token) =>
        DownloadPhotoAsync(new InputPeerPhotoFileLocation { peer = peer, photo_id = photo.photo_id }, photo.stripped_thumb, subject, token);

    private async Task<byte[]?> DownloadPhotoAsync(InputPeerPhotoFileLocation inputFileLocation, byte[]? strippedThumbnail, string subject, CancellationToken token)
    {
        var deadline = DateTime.UtcNow + PhotoDownloadBudget;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                using var memoryStream = new MemoryStream();
                await client.DownloadFileAsync(inputFileLocation, memoryStream).ConfigureAwait(false);
                await memoryStream.FlushAsync(token).ConfigureAwait(false);

                if (memoryStream.Length > 0)
                    return memoryStream.ToArray();

                break;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (WTException ex) when (TelegramErrorClassifier.IsAuthRevoked(ex))
            {
                throw;
            }
            catch (WTException ex) when (TelegramErrorClassifier.IsFloodWait(ex))
            {
                var delay = ResolveFloodDelay(ex);
                if (DateTime.UtcNow + delay >= deadline)
                {
                    Log.Warning("Profile photo for {Subject} still FLOOD_WAIT after ~{Budget}s; using inline thumbnail",
                        subject, PhotoDownloadBudget.TotalSeconds);
                    break;
                }

                await Task.Delay(delay, token).ConfigureAwait(false);
            }
            // Telegram's own answer that the photo is not to be had. A broken connection or trouble at the server says nothing
            // of the photo: caught here, it would leave the thumbnail in the cache for good.
            catch (RpcException ex) when (!TelegramErrorClassifier.IsServerTrouble(ex))
            {
                Log.Warning(ex, "Failed to download Telegram profile photo for {Subject}; using inline thumbnail", subject);
                break;
            }
        }

        return StrippedThumbnail.Inflate(strippedThumbnail);
    }

    private static TimeSpan ResolveFloodDelay(WTException ex)
    {
        var delay = TimeSpan.FromSeconds(TelegramErrorClassifier.FloodWaitDelaySeconds(ex));
        return delay > MaxFloodDelay ? MaxFloodDelay : delay;
    }
}
