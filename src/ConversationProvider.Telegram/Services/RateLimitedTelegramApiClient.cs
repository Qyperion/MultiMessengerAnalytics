using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Settings;

namespace MultiMessengerAnalytics.ConversationProvider.Telegram.Services;

/// <summary>Only admission is serialized: the gate is released before the call, so calls run in parallel.</summary>
public sealed class RateLimitedTelegramApiClient : TelegramApiClientDecorator, ITelegramApiClient
{
    private readonly int _permitsPerWindow;
    private readonly TimeSpan _window;
    private readonly TimeSpan _minDelay;
    // Deliberately never disposed: AvailableWaitHandle is never touched, and in-flight WaitAsync callers at logout then
    // unwind through their own cancellation instead of an ObjectDisposedException.
    private readonly SemaphoreSlim _admissionGate = new(1, 1);
    private readonly TimeProvider _time;
    private readonly Queue<DateTimeOffset> _recentAdmissions = new();
    private DateTimeOffset _lastAdmission = DateTimeOffset.MinValue;

    public RateLimitedTelegramApiClient(
        ITelegramApiClient innerClient,
        RateLimitingSettings settings,
        TimeProvider? timeProvider = null)
        : base(innerClient)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _time = timeProvider ?? TimeProvider.System;

        _permitsPerWindow = Math.Max(1, settings.RequestsPerWindow);
        _window = TimeSpan.FromSeconds(Math.Max(1, settings.WindowSizeSeconds));
        _minDelay = TimeSpan.FromMilliseconds(Math.Max(0, settings.MinDelayBetweenRequestsMs));
    }

    public Task<DtoUser?> GetUserInfo(CancellationToken token)
        => Guard(t => Inner.GetUserInfo(t), token);

    public Task<DtoUser?> GetUserInfo(long userId, long accessHash, CancellationToken token)
        => Guard(t => Inner.GetUserInfo(userId, accessHash, t), token);

    public Task<DtoUserConversations> GetUserConversations(CancellationToken token)
        => Guard(t => Inner.GetUserConversations(t), token);

    public Task<byte[]?> GetPhotoBytes(DtoUser? user, CancellationToken token)
        => Guard(t => Inner.GetPhotoBytes(user, t), token);

    public Task<byte[]?> GetChatPhotoBytes(DtoChat? chat, CancellationToken token)
        => Guard(t => Inner.GetChatPhotoBytes(chat, t), token);

    public Task<byte[]?> GetChannelPhotoBytes(DtoChannel? channel, CancellationToken token)
        => Guard(t => Inner.GetChannelPhotoBytes(channel, t), token);

    public Task<IReadOnlyCollection<DtoMessage>> GetHistoryPage(DtoInputPeer inputPeer, string? lastMessageId, int offset, int minId, CancellationToken token)
        => Guard(t => Inner.GetHistoryPage(inputPeer, lastMessageId, offset, minId, t), token);

    public Task<IReadOnlyList<DtoMessageReactor>> GetMessageReactors(DtoInputPeer inputPeer, string messageId, CancellationToken token)
        => Guard(t => Inner.GetMessageReactors(inputPeer, messageId, t), token);

    public Task<IReadOnlyList<DtoMessageCounters>> GetMessageCounters(DtoInputPeer inputPeer, IReadOnlyList<string> messageIds, CancellationToken token)
        => Guard(t => Inner.GetMessageCounters(inputPeer, messageIds, t), token);

    public Task<IReadOnlyList<DtoUser>> GetMessageAuthors(DtoInputPeer inputPeer, IReadOnlyList<DtoMessageAuthor> authors, CancellationToken token)
        => Guard(t => Inner.GetMessageAuthors(inputPeer, authors, t), token);

    public Task<byte[]?> GetStickerPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token)
        => Guard(t => Inner.GetStickerPreviewBytes(inputPeer, messageId, t), token);

    public Task<string?> GetStickerSetTitle(long setId, long accessHash, CancellationToken token)
        => Guard(t => Inner.GetStickerSetTitle(setId, accessHash, t), token);

    public Task<byte[]?> GetMediaPreviewBytes(DtoInputPeer inputPeer, string messageId, CancellationToken token)
        => Guard(t => Inner.GetMediaPreviewBytes(inputPeer, messageId, t), token);

    public Task<DtoMessagesContainer> GetLastMessageContainer(DtoInputPeer inputPeer, CancellationToken token)
        => Guard(t => Inner.GetLastMessageContainer(inputPeer, t), token);

    public Task<DtoChatRoster> GetChatRoster(DtoInputPeer group, CancellationToken token)
        => Guard(t => Inner.GetChatRoster(group, t), token);

    public Task<CodeDelivery?> SendCode(string mobilePhone, CancellationToken cancellationToken = default)
        => Guard(t => Inner.SendCode(mobilePhone, t), cancellationToken);

    public Task<CodeDelivery?> ResendCode(string mobilePhone, CancellationToken cancellationToken = default)
        => Guard(t => Inner.ResendCode(mobilePhone, t), cancellationToken);

    public Task<DtoUser?> AcceptCode(string phoneNumber, string? receivedCode, CancellationToken cancellationToken = default)
        => Guard(t => Inner.AcceptCode(phoneNumber, receivedCode, t), cancellationToken);

    public Task<DtoUser?> AcceptPassword(string? password, CancellationToken cancellationToken = default)
        => Guard(t => Inner.AcceptPassword(password, t), cancellationToken);

    private async Task<T> Guard<T>(Func<CancellationToken, Task<T>> call, CancellationToken token)
    {
        await WaitForRateLimitAsync(token).ConfigureAwait(false);
        return await call(token).ConfigureAwait(false);
    }

    private async Task WaitForRateLimitAsync(CancellationToken token)
    {
        await _admissionGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            PurgeExpired(_time.GetUtcNow());

            while (_recentAdmissions.Count >= _permitsPerWindow)
            {
                var delay = _recentAdmissions.Peek() + _window - _time.GetUtcNow();
                if (delay > TimeSpan.Zero)
                    await Task.Delay(delay, _time, token).ConfigureAwait(false);

                PurgeExpired(_time.GetUtcNow());
            }

            if (_minDelay > TimeSpan.Zero)
            {
                var sinceLast = _time.GetUtcNow() - _lastAdmission;
                if (sinceLast < _minDelay)
                    await Task.Delay(_minDelay - sinceLast, _time, token).ConfigureAwait(false);
            }

            var now = _time.GetUtcNow();
            _lastAdmission = now;
            _recentAdmissions.Enqueue(now);
            PurgeExpired(now);
        }
        finally
        {
            _admissionGate.Release();
        }
    }

    private void PurgeExpired(DateTimeOffset now)
    {
        var cutoff = now - _window;
        while (_recentAdmissions.Count > 0 && _recentAdmissions.Peek() <= cutoff)
            _recentAdmissions.Dequeue();
    }
}
