using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Diagnostics;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.TestData.Live;
using MultiMessengerAnalytics.TestData.Scenario;

using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace MultiMessengerAnalytics.ConversationProvider.Synthetic;

/// <summary>One session of the made-up messenger: it signs in by phone, code and, where the scenario asks, a password,
/// serves the world of <see cref="SyntheticWorld"/> as a live messenger does and breaks where its scenario says. Every
/// call goes into the diagnostics log, as the live provider's do.</summary>
public sealed class SyntheticDataProvider : IDataProvider
{
    /// <summary>The row of the session's sign-in, which holds the number it signed in with.</summary>
    public const string SignInKey = "synthetic-sign-in";

    private const string NotSignedIn = "The session is not signed in.";

    public static ProviderProfile SyntheticProfile { get; } = new(
        SyntheticConversationProviderInfo.MessengerDisplayName,
        Enum.GetValues<ProviderCapabilities>().Aggregate(ProviderCapabilities.None, (all, capability) => all | capability),
        Enum.GetValues<ProviderData>().Aggregate(ProviderData.None, (all, kind) => all | kind),
        ProviderMediaTypes.Attachments,
        ConversationKinds.Private | ConversationKinds.Bots | ConversationKinds.Groups | ConversationKinds.Channels)
    {
        MessengerName = SyntheticConversationProviderInfo.MessengerDisplayName,
        OwnChatName = "My Notes",
        ServiceAccountIds = new HashSet<string> { SyntheticWorld.Service.Id.ToString(CultureInfo.InvariantCulture) },
        CustomReactionEmoji = "Lumen custom emoji",
        UnattributedReactions = "Lumen names who reacted to a group's message only when asked and never names it in a channel",
    };

    private readonly IConversationProviderCache _cache;
    private readonly IApiCallRecorder _recorder;
    private readonly string? _sessionId;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, int> _pageAttempts = new(StringComparer.Ordinal);

    private SignedIn? _signedIn;
    private int _listReads;
    private int _pagesAsked;
    private string? _faultedPage;
    private int _failingChatReads;

    private SyntheticDataProvider(string sessionId, IConversationProviderCache cache, IApiCallRecorder recorder)
    {
        _cache = cache;
        _recorder = recorder;
        _sessionId = DiagnosticsMasking.Session(sessionId);
    }

    /// <summary>Opens the session signed in when its cache holds a sign-in, as the live provider resumes one.</summary>
    public static async Task<SyntheticDataProvider> OpenAsync(string sessionId, IConversationProviderCache cache, IApiCallRecorder recorder)
    {
        ArgumentNullException.ThrowIfNull(cache);

        var provider = new SyntheticDataProvider(sessionId, cache, recorder);
        if (await cache.GetAuth(SignInKey).ConfigureAwait(false) is { Length: > 0 } phone
            && SyntheticScenarios.ByPhone(Encoding.UTF8.GetString(phone)) is { } scenario)
            provider.Open(scenario);

        return provider;
    }

    public bool IsAuthorized => _signedIn is not null;

    public ProviderProfile Profile => SyntheticProfile;

    /// <summary>The scenario the session signed in to; null before the sign-in ends.</summary>
    public SyntheticScenario? Scenario => _signedIn?.Scenario;

    public async Task<IAuthProvider?> GetNextAuthProvider(IAuthProvider? currentProvider, CancellationToken cancellationToken = default)
    {
        switch (currentProvider)
        {
            case null:
                return new PhoneAuthProvider(null);

            case PhoneAuthProvider { Phone: var phone }:
                return await Track("SendCode", $"phone={DiagnosticsMasking.Phone(phone ?? string.Empty)}", () => Task.FromResult<IAuthProvider?>(SendCode(phone)))
                    .ConfigureAwait(false);

            case ResendCodeAuthProvider { Phone: var phone }:
                return await Track("ResendCode", $"phone={DiagnosticsMasking.Phone(phone)}", () => Task.FromResult<IAuthProvider?>(SendCode(phone)))
                    .ConfigureAwait(false);

            case PhoneCodeAuthProvider codeStep:
                return await Track("AcceptCode", $"phone={DiagnosticsMasking.Phone(codeStep.Phone)}, code={DiagnosticsMasking.Redacted}", () => AcceptCodeAsync(codeStep))
                    .ConfigureAwait(false);

            case PasswordAuthProvider passwordStep:
                return await Track("AcceptPassword", $"password={DiagnosticsMasking.Redacted}", () => AcceptPasswordAsync(passwordStep))
                    .ConfigureAwait(false);

            default:
                throw new InvalidOperationException($"The made-up messenger has no sign-in step {currentProvider.GetType().Name}.");
        }
    }

    public Task<DtoUserConversations> GetUserConversations(CancellationToken cancellationToken = default) =>
        Track(nameof(GetUserConversations), null, async () =>
        {
            var signedIn = Signed();
            var reads = Interlocked.Increment(ref _listReads);
            switch (signedIn.Scenario.Fault)
            {
                case SyntheticFault.ListFailsFirst when reads == 1:
                    throw new ProviderThrottledException(
                        Profile.MessengerName, SyntheticScenarios.ListWait, new InvalidOperationException("The conversation list asked to wait."));
                case SyntheticFault.UnexpectedListFailure:
                    throw new InvalidOperationException("The conversation list broke in a way no provider words.");
                case SyntheticFault.SlowPages:
                    await Task.Delay(SyntheticScenarios.SlowListDelay, cancellationToken).ConfigureAwait(false);
                    break;
                case SyntheticFault.GrowsOnRefresh when reads > 1:
                    await Task.Delay(SyntheticScenarios.RefreshDelay, cancellationToken).ConfigureAwait(false);
                    signedIn = Grow(signedIn, steps: reads - 1);
                    break;
            }

            return signedIn.Account.Conversations();
        });

    public Task<DtoUser> GetUserInfo(CancellationToken cancellationToken = default) =>
        Track(nameof(GetUserInfo), "self", () => Task.FromResult(Signed().Account.Owner));

    public Task<byte[]> GetPhoto(DtoUser user, CancellationToken cancellationToken = default) =>
        Track("GetPhotoBytes", $"userId={user?.Id}", () => PhotoAsync(user?.Id?.Id));

    public Task<byte[]> GetChatPhoto(DtoChat chat, CancellationToken cancellationToken = default) =>
        Track("GetChatPhotoBytes", $"chatId={chat?.Id}", () => PhotoAsync(chat?.Id));

    public Task<byte[]> GetChannelPhoto(DtoChannel channel, CancellationToken cancellationToken = default) =>
        Track("GetChannelPhotoBytes", $"channelId={channel?.Id}", () => PhotoAsync(channel?.Id));

    public Task<DtoChatRoster> GetChatRoster(DtoInputPeer group, CancellationToken cancellationToken = default) =>
        Track(nameof(GetChatRoster), $"peer={Describe(group)}", () => Task.FromResult(ChatOf(group).Roster()));

    // The live provider counts by reading the newest message, and its log says so.
    public Task<int> GetMessagesCount(DtoInputPeer inputPeer, CancellationToken cancellationToken = default) =>
        Track(nameof(GetLastMessageContainer), $"peer={Describe(inputPeer)}", () => Task.FromResult(ChatOf(inputPeer).Count));

    public Task<DtoMessagesContainer> GetLastMessageContainer(DtoInputPeer inputPeer, CancellationToken cancellationToken = default) =>
        Track(nameof(GetLastMessageContainer), $"peer={Describe(inputPeer)}", () => Task.FromResult(ChatOf(inputPeer).Newest()));

    public Task<IReadOnlyCollection<DtoMessage>> GetRequestedMessages(MessageDownloadParameters parameters, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        return Track(
            "GetHistoryPage",
            $"peer={Describe(parameters.InputPeer)}, lastId={parameters.LastMessageId}, offset={parameters.Offset}, minId={parameters.MinMessageId}",
            async () =>
            {
                var signedIn = Signed();
                var chat = ChatOf(parameters.InputPeer);
                await BeforeHistoryAsync(signedIn.Scenario, chat, parameters, cancellationToken).ConfigureAwait(false);
                return (IReadOnlyCollection<DtoMessage>)chat.Page(parameters.LastMessageId, parameters.Offset, parameters.MinMessageId);
            });
    }

    public Task<IReadOnlyList<DtoMessageReactor>> GetMessageReactors(DtoInputPeer inputPeer, string messageId, CancellationToken cancellationToken = default) =>
        Track(nameof(GetMessageReactors), $"peer={Describe(inputPeer)}, id={messageId}", () =>
        {
            FailIfOptionalCallsFail();
            return Task.FromResult(ChatOf(inputPeer).ReactorsOf(messageId));
        });

    public Task<IReadOnlyList<DtoMessageCounters>> GetMessageCounters(DtoInputPeer inputPeer, IReadOnlyList<string> messageIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messageIds);
        if (messageIds.Count > ProviderLimits.MessageCountersBatchSize)
            throw new ArgumentException($"At most {ProviderLimits.MessageCountersBatchSize} ids go in one call.", nameof(messageIds));

        return Track(nameof(GetMessageCounters), $"peer={Describe(inputPeer)}, ids={messageIds.Count}", () =>
        {
            FailIfOptionalCallsFail();
            var chat = ChatOf(inputPeer);
            return Task.FromResult<IReadOnlyList<DtoMessageCounters>>([.. messageIds.Select(chat.CountersOf).OfType<DtoMessageCounters>()]);
        });
    }

    public Task<IReadOnlyList<DtoUser>> GetMessageAuthors(DtoInputPeer inputPeer, IReadOnlyList<DtoMessageAuthor> authors, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authors);
        if (authors.Count > ProviderLimits.MessageAuthorsBatchSize)
            throw new ArgumentException($"At most {ProviderLimits.MessageAuthorsBatchSize} authors go in one call.", nameof(authors));

        return Track(nameof(GetMessageAuthors), $"peer={Describe(inputPeer)}, authors={authors.Count}", () =>
        {
            var account = Signed().Account;
            return Task.FromResult<IReadOnlyList<DtoUser>>([.. authors.Select(author => account.UserOf(author.UserId)).OfType<DtoUser>()]);
        });
    }

    public Task<byte[]> GetStickerPreview(DtoInputPeer inputPeer, string messageId, CancellationToken cancellationToken = default) =>
        Track("GetStickerPreviewBytes", $"peer={Describe(inputPeer)}, id={messageId}", () => Task.FromResult(
            ChatOf(inputPeer).EntryOf(messageId) is Message { Attachment.Sticker: not null } ? SyntheticPictures.PictureOf(NumberOf(messageId)) : []));

    public Task<string?> GetStickerSetTitle(long setId, long accessHash, CancellationToken cancellationToken = default) =>
        Track(nameof(GetStickerSetTitle), string.Create(CultureInfo.InvariantCulture, $"setId={setId}"), () => Task.FromResult(Signed().Account.StickerPackTitle(setId)));

    public Task<byte[]> GetMediaPreview(DtoInputPeer inputPeer, string messageId, CancellationToken cancellationToken = default) =>
        Track("GetMediaPreviewBytes", $"peer={Describe(inputPeer)}, id={messageId}", () => Task.FromResult(
            ChatOf(inputPeer).EntryOf(messageId) is Message { Attachment.Kind: AttachmentKind.Photo or AttachmentKind.Video or AttachmentKind.Animation or AttachmentKind.VideoMessage }
                ? SyntheticPictures.PictureOf(NumberOf(messageId))
                : []));

    private static PhoneCodeAuthProvider SendCode(string? phone) =>
        phone is not null && SyntheticScenarios.ByPhone(phone) is not null
            ? new PhoneCodeAuthProvider(phone) { Delivery = new CodeDelivery(CodeChannel.Sms, SyntheticScenarios.Code.Length) }
            : throw new SignInRejectedException(SignInRejection.InvalidPhone);

    private async Task<IAuthProvider?> AcceptCodeAsync(PhoneCodeAuthProvider codeStep)
    {
        var scenario = SyntheticScenarios.ByPhone(codeStep.Phone) ?? throw new SignInRejectedException(SignInRejection.InvalidPhone);
        if (!string.Equals(codeStep.Code, SyntheticScenarios.Code, StringComparison.Ordinal))
            throw new InvalidVerificationCodeException();

        if (scenario.AsksForPassword)
            return new PasswordAuthProvider(codeStep.Phone) { Hint = SyntheticScenarios.PasswordHint };

        await SignInAsync(scenario).ConfigureAwait(false);
        return null;
    }

    private async Task<IAuthProvider?> AcceptPasswordAsync(PasswordAuthProvider passwordStep)
    {
        var scenario = SyntheticScenarios.ByPhone(passwordStep.Phone) ?? throw new SignInRejectedException(SignInRejection.InvalidPhone);
        if (!string.Equals(passwordStep.Password, SyntheticScenarios.Password, StringComparison.Ordinal))
            throw new InvalidPasswordException();

        await SignInAsync(scenario).ConfigureAwait(false);
        return null;
    }

    // Kept before the app finalizes the sign-in: a repeat sign-in of the account moves this row into its earlier session.
    private async Task SignInAsync(SyntheticScenario scenario)
    {
        await _cache.SetAuth(SignInKey, Encoding.UTF8.GetBytes(scenario.Phone)).ConfigureAwait(false);
        Open(scenario);
    }

    private void Open(SyntheticScenario scenario) =>
        _signedIn = new SignedIn(scenario, LiveAccount.Of(scenario.World ?? SyntheticWorld.Base, scenario.Owner));

    private SignedIn Grow(SignedIn signedIn, int steps)
    {
        var grown = signedIn with { Account = LiveAccount.Of(SyntheticWorld.Grown(SyntheticWorld.Base, steps), signedIn.Scenario.Owner) };
        _signedIn = grown;
        return grown;
    }

    private SignedIn Signed() => _signedIn ?? throw new InvalidOperationException(NotSignedIn);

    private LiveChat ChatOf(DtoInputPeer peer) =>
        Signed().Account.ChatOf(peer) ?? throw new InvalidOperationException($"No chat {Describe(peer)} in the account.");

    private Task<byte[]> PhotoAsync(string? ownerId)
    {
        _ = Signed();
        FailIfOptionalCallsFail();
        return Task.FromResult(long.TryParse(ownerId, CultureInfo.InvariantCulture, out var id) ? SyntheticPictures.PhotoOf(id) : []);
    }

    private void FailIfOptionalCallsFail()
    {
        if (Signed().Scenario.Fault == SyntheticFault.OptionalCallsFail)
            throw new InvalidOperationException("This call fails in this scenario.");
    }

    private async Task BeforeHistoryAsync(SyntheticScenario scenario, LiveChat chat, MessageDownloadParameters parameters, CancellationToken cancellationToken)
    {
        var isFailingChat = chat.Kind == ConversationKind.Private
            && string.Equals(chat.Id, SyntheticScenarios.FailingChatPartner.Id.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        switch (scenario.Fault)
        {
            case SyntheticFault.SlowPages:
                await Task.Delay(SyntheticScenarios.SlowPageDelay, cancellationToken).ConfigureAwait(false);
                break;
            case SyntheticFault.ThrottledPage when AttemptOfFaultedPage(chat, parameters) == 1:
                throw new ProviderThrottledException(
                    Profile.MessengerName, SyntheticScenarios.ThrottleWait, new InvalidOperationException("The history asked to wait."));
            case SyntheticFault.BrokenPage when AttemptOfFaultedPage(chat, parameters) is >= 1 and <= SyntheticScenarios.BreaksOfAPage:
                throw new TransientProviderException(new IOException("The connection broke off."));
            case SyntheticFault.ChatFailsFirst when isFailingChat && Interlocked.Increment(ref _failingChatReads) == 1:
                throw new InvalidOperationException("The history of this chat failed on its first read.");
            case SyntheticFault.ChatFailsAlways when isFailingChat:
                throw new InvalidOperationException("The history of this chat always fails.");
        }
    }

    /// <returns>Which try of the faulted page this request is, from 1; 0 for any other page. A page asked for again is
    /// the same page, so a retry counts as its next try.</returns>
    private int AttemptOfFaultedPage(LiveChat chat, MessageDownloadParameters parameters)
    {
        var page = string.Create(CultureInfo.InvariantCulture,
            $"{chat.Kind}:{chat.Id}:{parameters.LastMessageId}:{parameters.Offset}:{parameters.MinMessageId}");
        lock (_lock)
        {
            if (!_pageAttempts.TryGetValue(page, out var attempts) && ++_pagesAsked == SyntheticScenarios.FaultedPage)
                _faultedPage = page;

            _pageAttempts[page] = ++attempts;
            return string.Equals(page, _faultedPage, StringComparison.Ordinal) ? attempts : 0;
        }
    }

    private async Task<T> Track<T>(string operation, string? parameters, Func<Task<T>> call)
    {
        var record = new ApiCallRecord
        {
            TimestampUtc = DateTime.UtcNow,
            Provider = SyntheticConversationProviderInfo.Name,
            SessionId = _sessionId,
            Operation = operation,
            Parameters = parameters,
        };
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var result = await call().ConfigureAwait(false);
            record.Status = ApiCallStatus.Success;
            return result;
        }
        catch (Exception exception)
        {
            (record.Status, record.Detail) = exception switch
            {
                OperationCanceledException => (ApiCallStatus.Canceled, null),
                ProviderThrottledException { RetryAfter: { } wait } => (ApiCallStatus.FloodWait, $"Asked to wait {wait.TotalSeconds.ToString(CultureInfo.InvariantCulture)} s"),
                _ => (ApiCallStatus.Error, $"{exception.GetType().Name}: {exception.Message}"),
            };
            throw;
        }
        finally
        {
            record.DurationMs = stopwatch.ElapsedMilliseconds;
            _recorder.Record(record);
        }
    }

    private static long NumberOf(string messageId) => long.TryParse(messageId, CultureInfo.InvariantCulture, out var number) ? number : 0;

    private static string Describe(DtoInputPeer? peer) => peer is null ? "(null)" : $"{peer.PeerType}:{peer.Id}";

    private sealed record SignedIn(SyntheticScenario Scenario, LiveAccount Account);
}
