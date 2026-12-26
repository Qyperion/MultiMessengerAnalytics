using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using System.Globalization;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>Streams an export into rows of its own beside the corpus in use, a page at a time, saved in batches of
/// pages; what it read changes nothing until <see cref="ExportCorpusUpdate"/> commits it. Whatever stops it — a broken
/// file, a reader that leaves a chat open, a cancellation, a batch that cannot be saved — takes its rows with it.</summary>
internal sealed class ExportCorpusImporter(ExportCorpusStore store, ExportFileReader read, TimeProvider clock)
{
    public async Task<StagedExport> StageAsync(Stream stream, IProgress<ExportReadProgress>? progress, CancellationToken cancellationToken)
    {
        var writer = store.OpenWriter(ExportCorpusKeys.NewToken(clock.GetUtcNow()));
        try
        {
            var sink = new CorpusSink(store, writer);
            var summary = await read(stream, sink, progress, cancellationToken).ConfigureAwait(false);
            sink.EnsureAllCompleted();
            await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
            return new StagedExport(writer.Token, summary, sink.Conversations, sink.Chats, sink.GroupAuthors)
            {
                OwnerPlaceholderChats = sink.OwnerPlaceholderChats,
                CopyOfNameIds = sink.CopyOfNameIds,
                UpgradedGroups = sink.UpgradedGroups,
            };
        }
        catch
        {
            await store.DeleteImportAsync(writer.Token, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private sealed class CorpusSink(ExportCorpusStore store, ExportCorpusWriter writer) : IExportCorpusSink
    {
        private readonly List<DtoDialog> _dialogs = [];
        private readonly List<DtoChat> _chats = [];
        private readonly List<DtoChannel> _channels = [];
        private readonly List<ExportCorpusChat> _entries = [];
        private readonly List<ExportGroupAuthor> _groupAuthors = [];
        private readonly Dictionary<(ConversationKind Kind, string Id), ConversationPages> _open = [];
        private readonly HashSet<(ConversationKind Kind, string Id)> _ownerPlaceholderChats = [];
        private readonly List<string> _copyOfNameIds = [];
        private readonly List<DtoChat> _upgradedGroups = [];
        private ConversationPages? _begun;

        public DtoUserConversations Conversations => new() { Dialogs = _dialogs, Chats = _chats, Channels = _channels };

        public IReadOnlyList<ExportCorpusChat> Chats => _entries;

        public IReadOnlySet<(ConversationKind Kind, string Id)> OwnerPlaceholderChats => _ownerPlaceholderChats;

        public IReadOnlyList<string> CopyOfNameIds => _copyOfNameIds;

        public IReadOnlyList<DtoChat> UpgradedGroups => _upgradedGroups;

        public IReadOnlyList<ExportGroupAuthor> GroupAuthors => _groupAuthors;

        public ValueTask<IExportConversationSink> OpenConversationAsync(ConversationKind kind, string conversationId, CancellationToken cancellationToken)
        {
            if (_open.ContainsKey((kind, conversationId)))
                throw new InvalidOperationException($"The {kind} chat '{conversationId}' is opened while it is still open.");

            var pages = new ConversationPages(this, kind, conversationId);
            _open.Add((kind, conversationId), pages);
            return ValueTask.FromResult<IExportConversationSink>(pages);
        }

        public async ValueTask BeginConversationAsync(ConversationKind kind, string conversationId, CancellationToken cancellationToken) =>
            _begun = (ConversationPages)await OpenConversationAsync(kind, conversationId, cancellationToken).ConfigureAwait(false);

        public ValueTask MessageAsync(DtoMessage message, CancellationToken cancellationToken) =>
            Begun.MessageAsync(message, cancellationToken);

        public async ValueTask CompleteConversationAsync(ExportConversation conversation, CancellationToken cancellationToken)
        {
            await Begun.CompleteAsync(conversation, cancellationToken).ConfigureAwait(false);
            _begun = null;
        }

        public async ValueTask PassOverConversationAsync(CancellationToken cancellationToken)
        {
            var pages = Begun;
            _open.Remove((pages.Kind, pages.Id));
            _begun = null;
            await writer.DropChatAsync(pages.Kind, pages.Id, cancellationToken).ConfigureAwait(false);
        }

        public void EnsureAllCompleted()
        {
            if (_open.Keys.FirstOrDefault() is ({ } kind, { } id))
                throw new InvalidOperationException($"The reader left the {kind} chat '{id}' open at the end of the file.");
        }

        private ExportCorpusStore Store => store;

        private ExportCorpusWriter Writer => writer;

        private ConversationPages Begun =>
            _begun ?? throw new InvalidOperationException("A message or a completion comes with no chat begun.");

        private async Task CompleteAsync(ConversationPages pages, ExportConversation conversation, string stamp, CancellationToken cancellationToken)
        {
            _open.Remove((pages.Kind, pages.Id));
            if (pages.NamesOwnerPlaceholder || ExportOwnerPlaceholder.IsAmong(conversation.Participants)
                || (conversation.Roster is { } listed && ExportOwnerPlaceholder.IsAmong(listed.Users)))
                _ownerPlaceholderChats.Add((conversation.Kind, conversation.Id));

            if (conversation.CopyOfNameId is { } copyOfNameId)
                _copyOfNameIds.Add(copyOfNameId);

            if (conversation is { IsUpgradedGroup: true, Chat: { } upgraded })
                _upgradedGroups.Add(upgraded);

            var (serviceMessages, memberEvents) = (pages.ServiceMessages, pages.MemberEvents);
            if (conversation.Dialog is { } dialog)
                _dialogs.Add(dialog.WithCounts(ExportRowCounts.Of(dialog, stamp, serviceMessages, memberEvents)));

            if (conversation.Chat is { } chat)
            {
                _chats.Add(chat.WithCounts(ExportRowCounts.Of(chat, stamp, serviceMessages, memberEvents)));
                var roster = conversation.Roster ?? new DtoChatRoster { Users = conversation.Participants, Participants = [] };
                await writer.WriteRosterAsync(chat.Id, roster, cancellationToken).ConfigureAwait(false);
                NoteGroupAuthors(conversation);
            }

            if (conversation.Channel is { } channel)
                _channels.Add(channel.WithCounts(ExportRowCounts.Of(channel, stamp, serviceMessages, memberEvents)));

            _entries.Add(new ExportCorpusChat
            {
                Kind = conversation.Kind,
                Id = conversation.Id,
                Token = writer.Token,
                ContentStamp = stamp,
                JoinKey = conversation.JoinKey,
                TimeZone = conversation.ReadInZone?.Id,
                IsStretch = conversation.IsStretch,
                NameId = conversation.NameId,
            });
        }

        // Deleted accounts carry no name and so are no one the user can pick as themself; a member who wrote nothing is
        // no author either, as a member a group's events alone name.
        private void NoteGroupAuthors(ExportConversation conversation)
        {
            foreach (var participant in conversation.Participants)
            {
                var userId = participant.Id.Id;
                if (conversation.MessagesByParticipant.GetValueOrDefault(userId) is > 0 and var messages)
                    _groupAuthors.Add(new ExportGroupAuthor(userId, participant.FullName, conversation.Id, messages));
            }
        }

        /// <summary>The page being filled, and the id span and digest of every page already handed to the writer: where a
        /// late patch finds its message, and what the chat's content stamp is made of.</summary>
        private sealed class ConversationPages(CorpusSink sink, ConversationKind kind, string id) : IExportConversationSink
        {
            private readonly List<(long First, long Last)> _writtenPages = [];
            private readonly List<byte[]> _pageDigests = [];
            private readonly List<DtoMessage> _page = new(ExportCorpusKeys.MessagesPerPage);
            private long _lastNumber = long.MinValue;
            private bool _isCompleted;

            public ConversationKind Kind => kind;

            public string Id => id;

            public bool NamesOwnerPlaceholder { get; private set; }

            public int ServiceMessages { get; private set; }

            public int MemberEvents { get; private set; }

            private ExportCorpusWriter Writer => sink.Writer;

            public async ValueTask MessageAsync(DtoMessage message, CancellationToken cancellationToken)
            {
                EnsureOpen();
                NamesOwnerPlaceholder |= ExportOwnerPlaceholder.IsNamedIn(message);
                if (ExportCorpusChat.IsServiceMessage(message))
                    ServiceMessages++;

                if (ExportCorpusChat.IsMemberEvent(message))
                    MemberEvents++;

                var number = NumberOf(message.MessageId);
                if (number < _lastNumber)
                {
                    throw new InvalidOperationException(string.Create(
                        CultureInfo.InvariantCulture,
                        $"Message '{message.MessageId}' of the {kind} chat '{id}' comes after message {_lastNumber}: the ids of a chat may not go down."));
                }

                _lastNumber = number;
                _page.Add(message);
                if (_page.Count == ExportCorpusKeys.MessagesPerPage)
                    await FlushPageAsync(cancellationToken).ConfigureAwait(false);
            }

            public async ValueTask CompleteAsync(ExportConversation conversation, CancellationToken cancellationToken)
            {
                EnsureOpen();
                _isCompleted = true;
                if (_page.Count > 0)
                    await FlushPageAsync(cancellationToken).ConfigureAwait(false);

                await ApplyPatchesAsync(conversation.Patches, cancellationToken).ConfigureAwait(false);
                var data = conversation.Dialog?.Data ?? conversation.Chat?.Data ?? conversation.Channel?.Data;
                await sink.CompleteAsync(this, conversation, ExportContentStamp.Of(_pageDigests, data), cancellationToken).ConfigureAwait(false);
            }

            private void EnsureOpen()
            {
                if (_isCompleted)
                    throw new InvalidOperationException($"The {kind} chat '{id}' is written to after its completion.");
            }

            private async Task FlushPageAsync(CancellationToken cancellationToken)
            {
                _pageDigests.Add(await Writer.WritePageAsync(kind, id, _writtenPages.Count, _page, cancellationToken).ConfigureAwait(false));
                _writtenPages.Add((NumberOf(_page[0].MessageId), NumberOf(_page[^1].MessageId)));
                _page.Clear();
            }

            // A pin or a membership action is resolved only at the chat's end, when its message has left for the store.
            private async Task ApplyPatchesAsync(ExportMessagePatches patches, CancellationToken cancellationToken)
            {
                var patchedNumbers = patches.MessageIds.Select(ExportMessageNumbers.Of).OfType<long>().ToList();
                if (patchedNumbers.Count == 0)
                    return;

                // The pages are read back from the store, where the chat's last ones may not have arrived yet.
                await Writer.FlushAsync(cancellationToken).ConfigureAwait(false);

                for (var pageIndex = 0; pageIndex < _writtenPages.Count; pageIndex++)
                {
                    var (first, last) = _writtenPages[pageIndex];
                    if (!patchedNumbers.Exists(number => number >= first && number <= last))
                        continue;

                    var messages = await sink.Store.ReadPageAsync(new ExportCorpusChatKey(kind, id, Writer.Token), pageIndex, cancellationToken).ConfigureAwait(false)
                        ?? throw new IOException($"A page of the chat '{id}' written a moment ago cannot be read back.");

                    var changed = false;
                    foreach (var message in messages)
                        changed |= patches.ApplyTo(message);

                    if (changed)
                        _pageDigests[pageIndex] = await Writer.WritePageAsync(kind, id, pageIndex, messages, cancellationToken).ConfigureAwait(false);
                }
            }

            private static long NumberOf(string messageId) =>
                ExportMessageNumbers.Of(messageId) ?? throw new FormatException($"The message id '{messageId}' is not a number.");
        }
    }
}

/// <param name="MessagesCount">Theirs in the one group.</param>
internal sealed record ExportGroupAuthor(string UserId, string Name, string GroupId, int MessagesCount);

/// <summary>An import read into rows of its own, not yet the corpus in use.</summary>
/// <param name="GroupAuthors">Who wrote in the file's groups: whom to ask about when the file does not tell its owner.</param>
internal sealed record StagedExport(
    string Token,
    ExportSummary Summary,
    DtoUserConversations Conversations,
    IReadOnlyList<ExportCorpusChat> Chats,
    IReadOnlyList<ExportGroupAuthor> GroupAuthors)
{
    private static readonly IReadOnlySet<(ConversationKind Kind, string Id)> NoChats = new HashSet<(ConversationKind Kind, string Id)>();

    /// <summary>The chats that name the owner by <see cref="ExportOwnerPlaceholder"/>: none once the owner is settled.</summary>
    public IReadOnlySet<(ConversationKind Kind, string Id)> OwnerPlaceholderChats { get; init; } = NoChats;

    /// <summary><see cref="ExportConversation.CopyOfNameId"/> of the chats that have one.</summary>
    public IReadOnlyList<string> CopyOfNameIds { get; init; } = [];

    /// <inheritdoc cref="ExportConversation.IsUpgradedGroup"/>
    public IReadOnlyList<DtoChat> UpgradedGroups { get; init; } = [];
}
