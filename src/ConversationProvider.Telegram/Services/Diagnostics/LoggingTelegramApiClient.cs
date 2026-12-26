using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Diagnostics;
using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Services.Diagnostics;

public sealed class LoggingTelegramApiClient : TelegramApiClientDecorator, ITelegramApiClient
{
    private readonly IApiCallRecorder _recorder;
    private readonly string? _sessionId;

    public LoggingTelegramApiClient(ITelegramApiClient innerClient, IApiCallRecorder recorder, string sessionId)
        : base(innerClient)
    {
        ArgumentNullException.ThrowIfNull(recorder);

        _recorder = recorder;
        _sessionId = DiagnosticsMasking.Session(sessionId);
    }

    public Task<DtoUser?> GetUserInfo(CancellationToken token)
        => Track(nameof(GetUserInfo), "self", () => Inner.GetUserInfo(token));

    public Task<DtoUser?> GetUserInfo(long userId, long accessHash, CancellationToken token)
        => Track(nameof(GetUserInfo), string.Create(CultureInfo.InvariantCulture, $"userId={userId}"), () => Inner.GetUserInfo(userId, accessHash, token));

    public Task<DtoUserConversations> GetUserConversations(CancellationToken token)
        => Track(nameof(GetUserConversations), null, () => Inner.GetUserConversations(token));

    public Task<byte[]?> GetPhotoBytes(DtoUser? user, CancellationToken token)
        => Track(nameof(GetPhotoBytes), $"userId={user?.Id}", () => Inner.GetPhotoBytes(user, token));

    public Task<byte[]?> GetChatPhotoBytes(DtoChat? chat, CancellationToken token)
        => Track(nameof(GetChatPhotoBytes), $"chatId={chat?.Id}", () => Inner.GetChatPhotoBytes(chat, token));

    public Task<byte[]?> GetChannelPhotoBytes(DtoChannel? channel, CancellationToken token)
        => Track(nameof(GetChannelPhotoBytes), $"channelId={channel?.Id}", () => Inner.GetChannelPhotoBytes(channel, token));

    public Task<IReadOnlyCollection<DtoMessage>> GetHistoryPage(
        DtoInputPeer inputPeer,
        string? lastMessageId,
        int offset,
        int minId,
        CancellationToken token)
        => Track(
            nameof(GetHistoryPage),
            string.Create(CultureInfo.InvariantCulture, $"peer={Describe(inputPeer)}, lastId={lastMessageId}, offset={offset}, minId={minId}"),
            () => Inner.GetHistoryPage(inputPeer, lastMessageId, offset, minId, token));

    public Task<IReadOnlyList<DtoMessageReactor>> GetMessageReactors(DtoInputPeer inputPeer, string messageId, CancellationToken token)
        => Track(nameof(GetMessageReactors), $"peer={Describe(inputPeer)}, id={messageId}", () => Inner.GetMessageReactors(inputPeer, messageId, token));

    public Task<IReadOnlyList<DtoMessageCounters>> GetMessageCounters(DtoInputPeer inputPeer, IReadOnlyList<string> messageIds, CancellationToken token)
        => Track(nameof(GetMessageCounters), $"peer={Describe(inputPeer)}, ids={messageIds.Count}", () => Inner.GetMessageCounters(inputPeer, messageIds, token));

    public Task<IReadOnlyList<DtoUser>> GetMessageAuthors(DtoInputPeer inputPeer, IReadOnlyList<DtoMessageAuthor> authors, CancellationToken token)
        => Track(nameof(GetMessageAuthors), $"peer={Describe(inputPeer)}, authors={authors.Count}", () => Inner.GetMessageAuthors(inputPeer, authors, token));

    public Task<byte[]?> GetStickerPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token)
        => Track(nameof(GetStickerPreviewBytes), $"peer={Describe(inputPeer)}, id={messageId}", () => Inner.GetStickerPreviewBytes(inputPeer, messageId, token));

    public Task<string?> GetStickerSetTitle(long setId, long accessHash, CancellationToken token)
        => Track(nameof(GetStickerSetTitle), string.Create(CultureInfo.InvariantCulture, $"setId={setId}"), () => Inner.GetStickerSetTitle(setId, accessHash, token));

    public Task<byte[]?> GetMediaPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token)
        => Track(nameof(GetMediaPreviewBytes), $"peer={Describe(inputPeer)}, id={messageId}", () => Inner.GetMediaPreviewBytes(inputPeer, messageId, token));

    public Task<DtoMessagesContainer> GetLastMessageContainer(DtoInputPeer inputPeer, CancellationToken token)
        => Track(nameof(GetLastMessageContainer), $"peer={Describe(inputPeer)}", () => Inner.GetLastMessageContainer(inputPeer, token));

    public Task<DtoChatRoster> GetChatRoster(DtoInputPeer group, CancellationToken token)
        => Track(nameof(GetChatRoster), $"peer={Describe(group)}", () => Inner.GetChatRoster(group, token));

    public Task<CodeDelivery?> SendCode(string mobilePhone, CancellationToken cancellationToken = default)
        => Track(nameof(SendCode), $"phone={DiagnosticsMasking.Phone(mobilePhone)}", () => Inner.SendCode(mobilePhone, cancellationToken));

    public Task<CodeDelivery?> ResendCode(string mobilePhone, CancellationToken cancellationToken = default)
        => Track(nameof(ResendCode), $"phone={DiagnosticsMasking.Phone(mobilePhone)}", () => Inner.ResendCode(mobilePhone, cancellationToken));

    public Task<DtoUser?> AcceptCode(string phoneNumber, string? receivedCode, CancellationToken cancellationToken = default)
        => Track(
            nameof(AcceptCode),
            $"phone={DiagnosticsMasking.Phone(phoneNumber)}, code={DiagnosticsMasking.Redacted}",
            () => Inner.AcceptCode(phoneNumber, receivedCode, cancellationToken));

    public Task<DtoUser?> AcceptPassword(string? password, CancellationToken cancellationToken = default)
        => Track(nameof(AcceptPassword), $"password={DiagnosticsMasking.Redacted}", () => Inner.AcceptPassword(password, cancellationToken));

    private static string Describe(DtoInputPeer inputPeer)
        => inputPeer is null ? "(null)" : $"{inputPeer.PeerType}:{inputPeer.Id}";

    private async Task<T> Track<T>(string operation, string? parameters, Func<Task<T>> action)
    {
        var record = new ApiCallRecord
        {
            TimestampUtc = DateTime.UtcNow,
            Provider = TelegramConversationProviderInfo.Name,
            SessionId = _sessionId,
            Operation = operation,
            Parameters = parameters,
        };

        TelegramCallContext.Enter(operation);
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var result = await action().ConfigureAwait(false);
            stopwatch.Stop();
            record.DurationMs = stopwatch.ElapsedMilliseconds;
            record.Status = ApiCallStatus.Success;
            _recorder.Record(record);
            return result;
        }
        catch (Exception exception)
        {
            stopwatch.Stop();
            record.DurationMs = stopwatch.ElapsedMilliseconds;
            (record.Status, record.Detail) = TelegramErrorClassifier.Classify(exception);
            _recorder.Record(record);
            throw;
        }
        finally
        {
            TelegramCallContext.Exit(operation);
        }
    }
}
