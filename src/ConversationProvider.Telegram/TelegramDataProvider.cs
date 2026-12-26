using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;

using Serilog;

using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram;

public sealed class TelegramDataProvider(ITelegramApiClient apiClient) : IDataProvider, IDisposable
{
    private bool _disposed;

    public bool IsAuthorized => apiClient.IsAuthorized;

    /// <summary>The account that sends sign-in codes and service notifications.</summary>
    private const string ServiceNotificationsAccountId = "777000";

    private static readonly ProviderProfile TelegramProfile = new(
        "Telegram",
        ProviderCapabilities.RemoteHistory | ProviderCapabilities.LiveUpdates | ProviderCapabilities.Photos
        | ProviderCapabilities.ReactorLookup | ProviderCapabilities.StickerPictures | ProviderCapabilities.MediaPictures
        | ProviderCapabilities.AuthorLookup,
        ProviderData.PostCounters | ProviderData.Roster | ProviderData.CallKinds | ProviderData.Edits
        | ProviderData.EditDates | ProviderData.ExactEdits | ProviderData.Albums | ProviderData.Forwards | ProviderData.ForwardDates | ProviderData.ForwardSources
        | ProviderData.ReplyLinks | ProviderData.TextEntities | ProviderData.MemberEvents | ProviderData.MediaDetails
        | ProviderData.PeopleContacts | ProviderData.DeclinedCalls | ProviderData.CallDurations
        | ProviderData.RosterJoins | ProviderData.Reactions | ProviderData.Seconds | ProviderData.Calls | ProviderData.StickerPacks | ProviderData.InlineBots
        | ProviderData.Polls | ProviderData.Formatting,
        ProviderMediaTypes.Attachments,
        ConversationKinds.Private | ConversationKinds.Bots | ConversationKinds.Groups | ConversationKinds.Channels)
    {
        MessengerName = TelegramConversationProviderInfo.MessengerDisplayName,
        ServiceAccountIds = new HashSet<string> { ServiceNotificationsAccountId },
        CustomReactionEmoji = "Telegram premium/custom emoji",
        UnattributedReactions = "Telegram hides some reactors and caps the reactor lists it returns, reactions cached before reactor fetching was on carry no names",
    };

    public ProviderProfile Profile => TelegramProfile;

    public async Task<IAuthProvider?> GetNextAuthProvider(IAuthProvider? currentProvider, CancellationToken cancellationToken = default)
    {
        switch (currentProvider)
        {
            case null:
                return new PhoneAuthProvider(null);

            case PhoneAuthProvider phoneProvider:
                {
                    var phone = phoneProvider.Phone
                        ?? throw new InvalidOperationException("A phone number is required to request a login code.");
                    var delivery = await apiClient.SendCode(phone, cancellationToken).ConfigureAwait(false);
                    return new PhoneCodeAuthProvider(phone) { Delivery = delivery };
                }

            case ResendCodeAuthProvider resendProvider:
                {
                    var phone = resendProvider.Phone;
                    var delivery = await apiClient.ResendCode(phone, cancellationToken).ConfigureAwait(false);
                    return new PhoneCodeAuthProvider(phone) { Delivery = delivery };
                }

            case PhoneCodeAuthProvider phoneCodeProvider:
                {
                    var phone = phoneCodeProvider.Phone;
                    var code = phoneCodeProvider.Code;

                    try
                    {
                        await apiClient.AcceptCode(phone, code, cancellationToken).ConfigureAwait(false);
                        return null;
                    }
                    catch (PasswordRequiredException passwordRequired)
                    {
                        Log.Information("TelegramDataProvider: 2FA required, returning PasswordAuthProvider");
                        return new PasswordAuthProvider(phone) { Hint = passwordRequired.Hint };
                    }
                    // A wrong or rejected code is expected user input, not a provider fault.
                    catch (Exception ex) when (ex is not (InvalidVerificationCodeException or SignInRejectedException))
                    {
                        Log.Error(ex, "TelegramDataProvider: AcceptCode failed with {ExceptionType}", ex.GetType().FullName);
                        throw;
                    }
                }

            case PasswordAuthProvider passwordProvider:
                {
                    var password = passwordProvider.Password;
                    await apiClient.AcceptPassword(password, cancellationToken).ConfigureAwait(false);
                    return null;
                }

            default:
                throw new InvalidOperationException();
        }
    }

    public Task<DtoUserConversations> GetUserConversations(CancellationToken cancellationToken = default) =>
        DataCall(() => apiClient.GetUserConversations(cancellationToken), cancellationToken);

    public Task<DtoUser> GetUserInfo(CancellationToken cancellationToken = default) => DataCall(async () =>
    {
        var userInfo = await apiClient.GetUserInfo(cancellationToken).ConfigureAwait(false);

        return userInfo ?? throw new InvalidOperationException("The Telegram client reported no authenticated user.");
    }, cancellationToken);

    public Task<byte[]> GetPhoto(DtoUser user, CancellationToken cancellationToken = default) => FileCall(async () =>
    {
        // "min" users from Messages_GetAllDialogs have no PhotoLocation, so a Users_GetFullUser round-trip is needed.
        var effectiveUser = user;
        if ((user.Photo?.PhotoLocation) is null && user.AccessHash is not null)
        {
            effectiveUser = await apiClient.GetUserInfo(long.Parse(user.Id, CultureInfo.InvariantCulture), long.Parse(user.AccessHash, CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);

            // Kept on the caller's user, so a GetPhoto retried after a FLOOD_WAIT skips the full-user lookup.
            if ((effectiveUser?.Photo?.PhotoLocation) is not null)
                user.Photo = effectiveUser.Photo;
        }

        var photoBytes = await apiClient.GetPhotoBytes(effectiveUser, cancellationToken).ConfigureAwait(false);
        return photoBytes ?? [];
    }, cancellationToken);

    public Task<byte[]> GetChatPhoto(DtoChat chat, CancellationToken cancellationToken = default) => FileCall(async () =>
    {
        var photoBytes = await apiClient.GetChatPhotoBytes(chat, cancellationToken).ConfigureAwait(false);
        return photoBytes ?? [];
    }, cancellationToken);

    public Task<byte[]> GetChannelPhoto(DtoChannel channel, CancellationToken cancellationToken = default) => FileCall(async () =>
    {
        var photoBytes = await apiClient.GetChannelPhotoBytes(channel, cancellationToken).ConfigureAwait(false);
        return photoBytes ?? [];
    }, cancellationToken);

    public Task<DtoChatRoster> GetChatRoster(DtoInputPeer group, CancellationToken cancellationToken = default) =>
        DataCall(() => apiClient.GetChatRoster(group, cancellationToken), cancellationToken);

    public Task<int> GetMessagesCount(DtoInputPeer inputPeer, CancellationToken cancellationToken = default) => DataCall(async () =>
    {
        var messageContainer = await apiClient.GetLastMessageContainer(inputPeer, cancellationToken).ConfigureAwait(false);

        return messageContainer.Count;
    }, cancellationToken);

    public Task<DtoMessagesContainer> GetLastMessageContainer(DtoInputPeer inputPeer, CancellationToken cancellationToken = default) =>
        DataCall(() => apiClient.GetLastMessageContainer(inputPeer, cancellationToken), cancellationToken);

    public Task<IReadOnlyCollection<DtoMessage>> GetRequestedMessages(MessageDownloadParameters parameters, CancellationToken cancellationToken = default)
    {
        _ = int.TryParse(parameters.MinMessageId, CultureInfo.InvariantCulture, out var minId);
        return DataCall(() => apiClient.GetHistoryPage(parameters.InputPeer, parameters.LastMessageId, parameters.Offset, minId, cancellationToken), cancellationToken);
    }

    public Task<IReadOnlyList<DtoMessageReactor>> GetMessageReactors(DtoInputPeer inputPeer, string messageId, CancellationToken cancellationToken = default) =>
        DataCall(() => apiClient.GetMessageReactors(inputPeer, messageId, cancellationToken), cancellationToken);

    public Task<IReadOnlyList<DtoMessageCounters>> GetMessageCounters(DtoInputPeer inputPeer, IReadOnlyList<string> messageIds, CancellationToken cancellationToken = default) =>
        DataCall(() => apiClient.GetMessageCounters(inputPeer, messageIds, cancellationToken), cancellationToken);

    public Task<IReadOnlyList<DtoUser>> GetMessageAuthors(DtoInputPeer inputPeer, IReadOnlyList<DtoMessageAuthor> authors, CancellationToken cancellationToken = default) =>
        DataCall(() => apiClient.GetMessageAuthors(inputPeer, authors, cancellationToken), cancellationToken);

    public Task<byte[]> GetStickerPreview(DtoInputPeer inputPeer, string messageId, CancellationToken cancellationToken = default) => FileCall(async () =>
        await apiClient.GetStickerPreviewBytes(inputPeer, messageId, cancellationToken).ConfigureAwait(false) ?? [], cancellationToken);

    public Task<string?> GetStickerSetTitle(long setId, long accessHash, CancellationToken cancellationToken = default) =>
        DataCall(() => apiClient.GetStickerSetTitle(setId, accessHash, cancellationToken), cancellationToken);

    public Task<byte[]> GetMediaPreview(DtoInputPeer inputPeer, string messageId, CancellationToken cancellationToken = default) => FileCall(async () =>
        await apiClient.GetMediaPreviewBytes(inputPeer, messageId, cancellationToken).ConfigureAwait(false) ?? [], cancellationToken);

    // The session's end, throttling and a broken connection leave here in the words every provider shares, so the loading
    // that retries them or sends the user to sign in knows nothing of Telegram's own. Sign-in keeps Telegram's errors: its steps word them one by one.
    private static Task<T> DataCall<T>(Func<Task<T>> call, CancellationToken cancellationToken) => Call(call, isOfAFile: false, cancellationToken);

    private static Task<T> FileCall<T>(Func<Task<T>> call, CancellationToken cancellationToken) => Call(call, isOfAFile: true, cancellationToken);

    private static async Task<T> Call<T>(Func<Task<T>> call, bool isOfAFile, CancellationToken cancellationToken)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            if (TelegramErrorClassifier.AsProviderFailure(exception, TelegramProfile.MessengerName, isOfAFile) is { } failure)
                throw failure;

            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        (apiClient as IDisposable)?.Dispose();
        _disposed = true;
    }
}
