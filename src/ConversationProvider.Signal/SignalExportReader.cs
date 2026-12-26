using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Signal.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Signal.Reading;

using System.Globalization;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.Signal;

/// <summary>Reads Signal's export of chat history — <c>main.jsonl</c>, one record a line — front to back as it arrives:
/// the account, its recipients and chats first, then the messages of every chat mixed together in the order the device
/// stored them. Every chat stays open to the file's end and is written as its messages come, so the memory it takes
/// grows with the chats, not with the messages.</summary>
public static class SignalExportReader
{
    public static async Task<ExportSummary> ReadAsync(
        Stream stream, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(sink);

        using var lines = new JsonLinesReader(stream);
        var pump = new Pump(lines, sink, progress);
        await pump.ReadHeaderAsync(cancellationToken).ConfigureAwait(false);
        while (await pump.ReadNextAsync(cancellationToken).ConfigureAwait(false))
        {
        }

        await pump.EndAsync(cancellationToken).ConfigureAwait(false);
        return pump.Summarize();
    }

    private sealed class Pump
    {
        private readonly JsonLinesReader _lines;
        private readonly IExportCorpusSink _sink;
        private readonly ExportReadTally _tally;
        private readonly SignalDiagnostics _diagnostics = new();
        private readonly SignalPeople _people;
        private readonly SignalChats _chats;
        private readonly SignalMessageMapper _mapper;
        private readonly List<string> _unknownItemKeys = [];
        private long _exportedMs = long.MaxValue;

        public Pump(JsonLinesReader lines, IExportCorpusSink sink, IProgress<ExportReadProgress>? progress)
        {
            _lines = lines;
            _sink = sink;
            _tally = new ExportReadTally(progress, () => lines.BytesRead);
            _people = new SignalPeople();
            _chats = new SignalChats(_people, _diagnostics);
            _mapper = new SignalMessageMapper(_people, _diagnostics);
        }

        // The first line is the export's own header, not wrapped as every record after it is.
        public async ValueTask ReadHeaderAsync(CancellationToken cancellationToken)
        {
            JsonDocument? header;
            try
            {
                header = await _lines.ReadAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (JsonLinesException ex)
            {
                throw new SignalFormatException(SignalFormatProblem.NotJsonLines, ex);
            }

            using (header)
            {
                if (header?.RootElement is not { ValueKind: JsonValueKind.Object } root || !root.Has("version") || !root.Has("backupTimeMs"))
                    throw new SignalFormatException(SignalFormatProblem.NotSignalExport);

                if (root.MillisecondsOf("backupTimeMs") is { } exportedMs and > 0)
                    _exportedMs = exportedMs;
            }
        }

        /// <returns>False once the file ends.</returns>
        public async ValueTask<bool> ReadNextAsync(CancellationToken cancellationToken)
        {
            JsonDocument? line;
            try
            {
                line = await _lines.ReadAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (JsonLinesException ex)
            {
                throw new SignalFormatException(SignalFormatProblem.Damaged, ex) { ConversationName = _tally.ChatName };
            }

            if (line is null)
                return false;

            using (line)
                await TakeAsync(line.RootElement, cancellationToken).ConfigureAwait(false);

            _tally.ReportIfFarRead();
            return true;
        }

        // Complete in the order of the chats' ids, so the list does not hang on the order of the lines.
        public async ValueTask EndAsync(CancellationToken cancellationToken)
        {
            var chats = _chats.Chats
                .OrderBy(chat => chat.ConversationKind)
                .ThenBy(chat => chat.ConversationId, StringComparer.Ordinal);
            foreach (var chat in chats)
            {
                if (chat.Sink is not { } open)
                {
                    _diagnostics.EmptyChats++;
                    continue;
                }

                await open.CompleteAsync(chat.ToConversation(_people), cancellationToken).ConfigureAwait(false);
                _tally.NoteLastMessage(chat.LastMessageDate);
            }

            _tally.ChatName = null;
            _tally.Report();
        }

        public ExportSummary Summarize() => _tally.Summarize(_diagnostics.ToSummary() with { Owner = _people.Owner });

        private async ValueTask TakeAsync(JsonElement record, CancellationToken cancellationToken)
        {
            if (record.FirstKey() is not { } kind || record.GetProperty(kind) is not { ValueKind: JsonValueKind.Object } body)
                return;

            switch (kind)
            {
                case SignalKeys.Account:
                    _people.TakeAccount(body);
                    break;
                case SignalKeys.Recipient:
                    _chats.TakeRecipient(body);
                    break;
                case SignalKeys.Chat:
                    _chats.TakeChat(body);
                    break;
                case SignalKeys.ChatItem:
                    await TakeItemAsync(body, cancellationToken).ConfigureAwait(false);
                    break;
                case var known when SignalKeys.Frames.Contains(known):
                    break;
                default:
                    _diagnostics.UnknownFrames.Add(kind);
                    break;
            }
        }

        private async ValueTask TakeItemAsync(JsonElement record, CancellationToken cancellationToken)
        {
            _people.SettleOwnerAci();
            if (KindOf(record) is not { } kind)
                return;

            if (record.MillisecondsOf("dateSent") is not { } dateSentMs || record.GetProperty(kind).ValueKind != JsonValueKind.Object)
                return;

            var chatId = record.UInt64Of("chatId") ?? 0;
            if (_chats.ChatOf(chatId) is not { } chat)
                return;

            // An edited message is the last version, its earlier ones listed oldest first.
            long? firstSentMs = null;
            foreach (var revision in record.ItemsOf("revisions"))
            {
                firstSentMs = revision.MillisecondsOf("dateSent");
                break;
            }

            var sentMs = firstSentMs ?? dateSentMs;
            var item = new SignalItem(
                kind,
                record.GetProperty(kind),
                record.UInt64Of("authorId") ?? 0,
                sentMs,
                Math.Min(sentMs, _exportedMs),
                firstSentMs is null ? null : Math.Min(dateSentMs, _exportedMs),
                record.Has("pinDetails"));

            var drafts = _mapper.Map(item, chat);
            if (drafts.Count > 0)
                await WriteAsync(chat, item, drafts, cancellationToken).ConfigureAwait(false);
        }

        // What the item holds; the keys the reader does not know are counted, as kinds of message when the item holds
        // nothing it knows.
        private string? KindOf(JsonElement record)
        {
            string? kind = null;
            _unknownItemKeys.Clear();
            foreach (var property in record.EnumerateObject())
            {
                if (SignalKeys.ChatItemKinds.Contains(property.Name))
                    kind ??= property.Name;
                else if (!SignalKeys.ChatItemFields.Contains(property.Name))
                    _unknownItemKeys.Add(property.Name);
            }

            foreach (var key in _unknownItemKeys)
            {
                if (kind is null)
                    _diagnostics.UnknownMessageTypes.Add(key);
                else
                    _diagnostics.UnknownKeys.Add($"{SignalKeys.ChatItem}.{key}");
            }

            return kind;
        }

        private async ValueTask WriteAsync(SignalChat chat, SignalItem item, IReadOnlyList<SignalDraft> drafts, CancellationToken cancellationToken)
        {
            var date = DateTimeOffset.FromUnixTimeMilliseconds(item.DatedMs).UtcDateTime;
            DateTime? editDate = item.EditedMs is { } editedMs ? DateTimeOffset.FromUnixTimeMilliseconds(editedMs).UtcDateTime : null;
            long? firstId = null;
            foreach (var draft in drafts)
            {
                var id = chat.NextId(item.DatedMs);

                firstId ??= id;
                var message = draft.Message;
                message.MessageId = id.ToString(CultureInfo.InvariantCulture);
                message.Date = date;
                message.EditDate = editDate;
                message.IsPinned |= item.IsPinned;
                if (chat.Sink is null && IsNoOnesMessage(message))
                {
                    chat.Hold(draft);
                    continue;
                }

                var sink = chat.Sink ??= await OpenAsync(chat, cancellationToken).ConfigureAwait(false);
                foreach (var held in chat.TakeHeld())
                    await KeepAsync(chat, sink, held, cancellationToken).ConfigureAwait(false);

                await KeepAsync(chat, sink, draft, cancellationToken).ConfigureAwait(false);
            }

            // A quote of a deleted message stays unlinked, as no message of anyone is there to answer.
            if (firstId is { } remembered && item.Kind != SignalKeys.RemoteDeletedMessage)
                chat.Remember(item.AuthorRecipientId, item.SentMs, remembered);

            _tally.ChatName = chat.Title;
        }

        private async ValueTask KeepAsync(SignalChat chat, IExportConversationSink sink, SignalDraft draft, CancellationToken cancellationToken)
        {
            chat.Count(draft.Message, draft.Credited);
            if (IsTrace(draft.Message))
                _diagnostics.UnsentMessages++;

            await sink.MessageAsync(draft.Message, cancellationToken).ConfigureAwait(false);
            _tally.Message();
        }

        private static bool IsTrace(DtoMessage message) => message.ServiceEvent is { Kind: DtoServiceEventKind.MessageUnsent };

        private static bool IsNoOnesMessage(DtoMessage message) => message.ServiceAction is not null || IsTrace(message);

        private async ValueTask<IExportConversationSink> OpenAsync(SignalChat chat, CancellationToken cancellationToken)
        {
            _tally.Begin(chat.Shape, chat.Title);
            return await _sink.OpenConversationAsync(chat.ConversationKind, chat.ConversationId, cancellationToken).ConfigureAwait(false);
        }
    }
}
