using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>Serves a file imported into the session's corpus with the paging of a live provider. What a file cannot
/// tell comes back empty: photos, reactor lists, post counters.</summary>
/// <remarks>A file passed to <see cref="GetNextAuthProvider"/> goes through the steps of <see cref="FileImportSteps"/>.
/// A format gives only its reader and the words of its own: the store, the steps and the paging are the same for all.</remarks>
public abstract class FileImportDataProvider : IDataProvider, IProviderZoneChange, IFileImportFormat
{
    private readonly ExportCorpusInUse _corpus;
    private readonly FileImportSteps _steps;

    protected FileImportDataProvider(IConversationProviderCache cache, TimeProvider? clock)
    {
        ArgumentNullException.ThrowIfNull(cache);

        _corpus = new ExportCorpusInUse(new ExportCorpusStore(cache), clock ?? TimeProvider.System, this);
        _steps = new FileImportSteps(_corpus, this);
    }

    public bool IsAuthorized => _corpus.Current is not null;

    public abstract ProviderProfile Profile { get; }

    /// <summary>The account name of a file that does not tell which author is its owner, unless it is one chat's.</summary>
    protected abstract string OwnerlessName { get; }

    /// <inheritdoc cref="ExportFileReader"/>
    protected abstract Task<ExportSummary> ReadAsync(
        Stream stream, ExportFile file, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken);

    /// <summary>What the user is told an import took and passed over.</summary>
    protected abstract FileImportSummary Describe(ExportSummary summary);

    /// <summary>For a format whose reader names the zone each chat's times were read in
    /// (<see cref="ExportConversation.ReadInZone"/>); null where the times carry their own.</summary>
    protected internal virtual ExportZoneChange? ZoneChange => null;

    string IFileImportFormat.SourceName => Profile.SourceName;

    string IFileImportFormat.OwnerlessName => OwnerlessName;

    /// <summary>Reads what the session already keeps; a provider is not served before this.</summary>
    protected internal Task LoadAsync(CancellationToken cancellationToken) => _corpus.LoadAsync(cancellationToken);

    /// <summary>Reads each chat's times anew in <paramref name="to"/>, as the join of a repeat sign-in does, in one
    /// commit.</summary>
    public async Task<ConversationChanges> ChangeZoneAsync(TimeZoneInfo to, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(to);

        if (ZoneChange is not { } change)
            return new ConversationChanges();

        var corpus = _corpus.Require();
        var files = corpus.Committed.Files;
        ExportChatChange RetimingOf(ExportCorpusChat chat) => new(Swap: null, ExportRetiming.Of(chat, change, to));

        if (!files.Any(file => file.Chats.Any(chat => !RetimingOf(chat).ChangesNothing)))
            return new ConversationChanges();

        // A chat whose times stay keeps its rows where they are.
        var staged = new List<StagedExport>(files.Count);
        try
        {
            foreach (var file in files)
            {
                staged.Add(await ExportChatRewrite.RewriteAsync(
                    _corpus.Store, _corpus.Store, _corpus.NewToken(), file, RetimingOf, leavesUnchangedInPlace: true, cancellationToken)
                    .ConfigureAwait(false));
            }
        }
        catch
        {
            await _corpus.DropAsync(staged).ConfigureAwait(false);
            throw;
        }

        var (_, changes) = await _corpus.CommitAsync(staged, ExportOwnerRules.OwnerOf(corpus), cancellationToken).ConfigureAwait(false);
        return changes;
    }

    public Task<IAuthProvider?> GetNextAuthProvider(IAuthProvider? currentProvider, CancellationToken cancellationToken = default) =>
        _steps.NextAsync(currentProvider, cancellationToken);

    public async Task<DtoUserConversations> GetUserConversations(CancellationToken cancellationToken = default)
    {
        _corpus.Require();

        // Read anew every time: the app writes counters through the list it is given.
        return await _corpus.Store.RequireConversationsAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>For an export that does not tell its owner, a user with no id: no author is the account's own.</summary>
    public Task<DtoUser> GetUserInfo(CancellationToken cancellationToken = default)
    {
        var corpus = _corpus.Require();
        return Task.FromResult(corpus.Meta.Owner is { } owner ? owner with { } : corpus.NoOwner);
    }

    public Task<byte[]> GetPhoto(DtoUser user, CancellationToken cancellationToken = default) => Task.FromResult<byte[]>([]);

    public Task<byte[]> GetChatPhoto(DtoChat chat, CancellationToken cancellationToken = default) => Task.FromResult<byte[]>([]);

    public Task<byte[]> GetChannelPhoto(DtoChannel channel, CancellationToken cancellationToken = default) => Task.FromResult<byte[]>([]);

    public Task<byte[]> GetStickerPreview(DtoInputPeer inputPeer, string messageId, CancellationToken cancellationToken = default) =>
        Task.FromResult<byte[]>([]);

    public Task<string?> GetStickerSetTitle(long setId, long accessHash, CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);

    public Task<byte[]> GetMediaPreview(DtoInputPeer inputPeer, string messageId, CancellationToken cancellationToken = default) =>
        Task.FromResult<byte[]>([]);

    /// <summary>A bot in a group may read as a person: only the account's own chat with it tells it to be one, which an
    /// export may hold after the group or bring later, so the members are told as they are asked for.</summary>
    public async Task<DtoChatRoster> GetChatRoster(DtoInputPeer group, CancellationToken cancellationToken = default)
    {
        var corpus = _corpus.Require();
        if (corpus.Find(group) is not { } listed)
            return new DtoChatRoster();

        var roster = await _corpus.Store.ReadRosterAsync(listed.Key, cancellationToken).ConfigureAwait(false);
        return corpus.BotIds.Count == 0
            ? roster
            : roster with { Users = [.. roster.Users.Select(user => corpus.BotIds.Contains(user.Id.Id) ? user with { IsBot = true } : user)] };
    }

    public Task<int> GetMessagesCount(DtoInputPeer inputPeer, CancellationToken cancellationToken = default) =>
        Task.FromResult(_corpus.Require().Find(inputPeer)?.MessagesCount ?? 0);

    public async Task<DtoMessagesContainer> GetLastMessageContainer(DtoInputPeer inputPeer, CancellationToken cancellationToken = default)
    {
        if (_corpus.Require().Find(inputPeer) is not { MessagesCount: > 0 } conversation)
            return new DtoMessagesContainer { Count = 0, Messages = [] };

        var pages = new ExportCorpusPages(_corpus.Store, conversation.Key, conversation.MessagesCount, cancellationToken);
        return new DtoMessagesContainer
        {
            Count = conversation.MessagesCount,
            Messages = await pages.ReadRangeAsync(conversation.MessagesCount - 1, conversation.MessagesCount).ConfigureAwait(false),
        };
    }

    /// <summary>As a live provider pages a chat: the messages not above <see cref="MessageDownloadParameters.LastMessageId"/>
    /// and above <see cref="MessageDownloadParameters.MinMessageId"/>, newest first, a page of them starting
    /// <see cref="MessageDownloadParameters.Offset"/> down from the newest.</summary>
    public async Task<IReadOnlyCollection<DtoMessage>> GetRequestedMessages(MessageDownloadParameters parameters, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        if (_corpus.Require().Find(parameters.InputPeer) is not { MessagesCount: > 0 } conversation)
            return [];

        var pages = new ExportCorpusPages(_corpus.Store, conversation.Key, conversation.MessagesCount, cancellationToken);

        var upper = conversation.MessagesCount;
        if (ExportMessageNumbers.Of(parameters.LastMessageId) is { } anchor && anchor >= 0 && anchor < conversation.NewestMessageNumber)
            upper = await pages.CountUpToAsync(anchor).ConfigureAwait(false);

        var lower = 0;
        if (ExportMessageNumbers.Of(parameters.MinMessageId) is { } floor && floor > 0)
            lower = floor >= conversation.NewestMessageNumber ? upper : await pages.CountUpToAsync(floor).ConfigureAwait(false);

        var end = upper - Math.Max(parameters.Offset, 0);
        var start = Math.Max(end - ProviderLimits.MessagePageSize, lower);
        if (end <= start)
            return [];

        var messages = await pages.ReadRangeAsync(start, end).ConfigureAwait(false);
        messages.Reverse();
        return messages;
    }

    public Task<IReadOnlyList<DtoMessageReactor>> GetMessageReactors(DtoInputPeer inputPeer, string messageId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<DtoMessageReactor>>([]);

    public Task<IReadOnlyList<DtoMessageCounters>> GetMessageCounters(DtoInputPeer inputPeer, IReadOnlyList<string> messageIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<DtoMessageCounters>>([]);

    public Task<IReadOnlyList<DtoUser>> GetMessageAuthors(DtoInputPeer inputPeer, IReadOnlyList<DtoMessageAuthor> authors, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<DtoUser>>([]);

    Task<ExportSummary> IFileImportFormat.ReadAsync(
        Stream stream, ExportFile file, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken) =>
        ReadAsync(stream, file, sink, progress, cancellationToken);

    FileImportSummary IFileImportFormat.Describe(ExportSummary summary) => Describe(summary);
}
