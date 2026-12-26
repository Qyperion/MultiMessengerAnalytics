using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport.Reading;

using System.Globalization;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport;

/// <summary>Turns a Telegram Desktop JSON export into the provider's own models without holding a chat in memory.
/// Groups larger than the app analyzes, chats the account has left, supergroups cut down to the account's own messages,
/// Telegram's own chats and chats with no message of a person are passed over.</summary>
public static class TelegramExportReader
{
    public static async Task<ExportSummary> ReadAsync(
        Stream stream,
        IExportCorpusSink sink,
        IProgress<ExportReadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(sink);

        var reader = new TelegramExportJsonReader(stream);
        var pump = new Pump(reader, sink, progress);
        await reader.ReadAsync(pump, cancellationToken).ConfigureAwait(false);
        return pump.Summarize();
    }

    private sealed class Pump(TelegramExportJsonReader reader, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress) : ITelegramExportEvents
    {
        private readonly TelegramExportDiagnostics _diagnostics = new();
        private readonly Dictionary<string, string?> _ownerCandidates = new(StringComparer.Ordinal);
        private readonly ExportReadTally _tally = new(progress, () => reader.BytesConsumed);

        private TelegramExportChatAssembler? _chat;
        private ExportChatShape _shape;

        // A chat is begun in the sink by its first message of a person: the lines of the service before it wait here, so
        // a chat of such lines alone is passed over without holding more than them.
        private bool _isChatBegun;
        private readonly List<DtoMessage> _linesBeforeFirstMessage = [];

        // Only its messages tell how many members a group has: one that turns out larger is taken back from the sink
        // with the rows already written of it, and the rest of it is not read.
        private bool _isPassedOver;
        private long _rowsOfChat;

        private DtoUser? _owner;
        private int _skippedOwnMessagesGroups;
        private int _skippedLargeGroups;
        private int _skippedLeftChats;
        private int _skippedServiceChats;
        private int _skippedUnknownChats;
        private int _emptyChats;

        public ValueTask OwnerAsync(JsonElement personalInformation, CancellationToken cancellationToken)
        {
            if (personalInformation.Int64OrDigitsOf("user_id") is { } userId)
            {
                _owner = new DtoUser
                {
                    Id = userId.ToString(CultureInfo.InvariantCulture),
                    FirstName = personalInformation.StringOf("first_name") ?? string.Empty,
                    LastName = personalInformation.StringOf("last_name") ?? string.Empty,
                    UserName = (personalInformation.StringOf("username") ?? string.Empty).TrimStart('@'),
                    Phone = string.Concat((personalInformation.StringOf("phone_number") ?? string.Empty).Where(char.IsAsciiDigit)),
                };
            }

            return ValueTask.CompletedTask;
        }

        public ValueTask<bool> BeginChatAsync(TelegramExportChatHeader header, CancellationToken cancellationToken)
        {
            if (header.IsLeft)
            {
                _skippedLeftChats++;
                return ValueTask.FromResult(false);
            }

            var type = TelegramExportChatTypes.Parse(header.Type);
            if (type == TelegramExportChatType.Service)
            {
                _skippedServiceChats++;
                return ValueTask.FromResult(false);
            }

            if (type == TelegramExportChatType.Unknown || header.Id is not { } chatId)
            {
                _skippedUnknownChats++;
                if (type == TelegramExportChatType.Unknown && header.Type is { } unknownType)
                    _diagnostics.UnknownChatTypes.Add(unknownType);
                return ValueTask.FromResult(false);
            }

            _chat = new TelegramExportChatAssembler(header, type, chatId, _diagnostics);
            _shape = TelegramExportChatTypes.ShapeOf(type);
            _isChatBegun = false;
            _isPassedOver = false;
            _rowsOfChat = 0;
            _linesBeforeFirstMessage.Clear();
            _tally.ChatName = header.Name;
            _tally.Report();
            return ValueTask.FromResult(true);
        }

        public async ValueTask MessageAsync(JsonElement message, CancellationToken cancellationToken)
        {
            if (_isPassedOver || _chat is not { } chat || chat.Add(message) is not { } dto)
                return;

            if (chat.IsLargeGroup)
            {
                await PassOverAsync(cancellationToken).ConfigureAwait(false);
                return;
            }

            if (!_isChatBegun)
            {
                if (!IsByAPerson(dto))
                {
                    _linesBeforeFirstMessage.Add(dto);
                    return;
                }

                await BeginInSinkAsync(chat, cancellationToken).ConfigureAwait(false);
            }

            await WriteAsync(dto, cancellationToken).ConfigureAwait(false);
        }

        public async ValueTask EndChatAsync(CancellationToken cancellationToken)
        {
            if (_chat is not { } chat)
                return;

            NoteOwnerCandidate(chat);
            if (_isPassedOver)
                _skippedLargeGroups++;
            else if (_isChatBegun && IsCutToOwnMessages(chat))
            {
                await PassOverAsync(cancellationToken).ConfigureAwait(false);
                _skippedOwnMessagesGroups++;
            }
            else if (_isChatBegun)
                await sink.CompleteConversationAsync(chat.Complete(_owner), cancellationToken).ConfigureAwait(false);
            else
                _emptyChats++;

            _tally.End(_isChatBegun ? chat.LastMessageDate : null);
            _chat = null;
            _isChatBegun = false;
            _isPassedOver = false;
            _rowsOfChat = 0;
            _linesBeforeFirstMessage.Clear();
        }

        // “Only my messages” is ticked by default for public groups, and the file does not say it was. In an export of the
        // whole account a supergroup without a line of anyone else is taken for one cut down so: kept, a crowd would show
        // as a group of one.
        private bool IsCutToOwnMessages(TelegramExportChatAssembler chat) =>
            chat.IsSupergroup && _owner is { } owner && chat.HoldsOnlyLinesOf(owner.Id.Id);

        private async ValueTask PassOverAsync(CancellationToken cancellationToken)
        {
            if (_isChatBegun)
            {
                await sink.PassOverConversationAsync(cancellationToken).ConfigureAwait(false);
                _tally.PassOver(_shape, _rowsOfChat);
            }

            _isPassedOver = true;
            _isChatBegun = false;
            _linesBeforeFirstMessage.Clear();
        }

        // What the analysis counts: a channel's post, or a line someone wrote; a member event carries no author either.
        private static bool IsByAPerson(DtoMessage message) => message.IsPost || !string.IsNullOrEmpty(message.FromId);

        private async ValueTask BeginInSinkAsync(TelegramExportChatAssembler chat, CancellationToken cancellationToken)
        {
            _tally.Count(_shape);
            await sink.BeginConversationAsync(chat.Kind, chat.ChatId, cancellationToken).ConfigureAwait(false);
            _isChatBegun = true;

            foreach (var line in _linesBeforeFirstMessage)
                await WriteAsync(line, cancellationToken).ConfigureAwait(false);
            _linesBeforeFirstMessage.Clear();
        }

        private async ValueTask WriteAsync(DtoMessage message, CancellationToken cancellationToken)
        {
            await sink.MessageAsync(message, cancellationToken).ConfigureAwait(false);
            _rowsOfChat++;
            _tally.Message();
        }

        public ExportSummary Summarize()
        {
            var owner = _owner;
            if (owner is null && _ownerCandidates.Count == 1)
            {
                var (ownerId, ownerName) = _ownerCandidates.Single();
                owner = TelegramExportChatAssembler.UserOf(ownerId, ownerName, isBot: false);
            }

            return _tally.Summarize(new ExportSummary
            {
                Owner = owner,
                IsOwnerDerived = _owner is null && owner is not null,
                SkippedOwnMessagesGroups = _skippedOwnMessagesGroups,
                SkippedLargeGroups = _skippedLargeGroups,
                SkippedLeftChats = _skippedLeftChats,
                SkippedServiceChats = _skippedServiceChats,
                SkippedUnknownChats = _skippedUnknownChats,
                EmptyChats = _emptyChats,
                UnknownChatTypes = [.. _diagnostics.UnknownChatTypes],
                UnknownMessageTypes = [.. _diagnostics.UnknownMessageTypes],
                UnknownActions = [.. _diagnostics.UnknownActions],
                UnknownEntityTypes = [.. _diagnostics.UnknownEntityTypes],
                IsSingleChat = reader.IsSingleChat,
            });
        }

        // In a chat with one person the partner's id is the chat's id, so the other author is the owner.
        private void NoteOwnerCandidate(TelegramExportChatAssembler chat)
        {
            if (_owner is not null)
                return;

            if (chat.IsSavedMessages)
            {
                _ownerCandidates[chat.ChatId] = chat.NameOf(chat.ChatId) ?? _ownerCandidates.GetValueOrDefault(chat.ChatId);
                return;
            }

            if (!chat.IsWithOnePerson)
                return;

            foreach (var authorId in chat.ParticipantIds)
            {
                if (authorId != chat.ChatId)
                    _ownerCandidates[authorId] = chat.NameOf(authorId) ?? _ownerCandidates.GetValueOrDefault(authorId);
            }
        }
    }
}
