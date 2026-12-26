using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;

using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport.Reading;

/// <summary>Reads both shapes of Telegram Desktop's <c>result.json</c>: the full export, with its chats under
/// <c>chats.list</c>, and the single-chat export, whose root is the chat itself.</summary>
public sealed class TelegramExportJsonReader(Stream stream, int bufferSize = TelegramExportJsonReader.DefaultBufferSize)
{
    public const int DefaultBufferSize = 256 * 1024;

    private JsonStreamCursor? _cursor;
    private long _bytesConsumed;
    private bool _isRootOpen;
    private string? _currentChatName;

    public long BytesConsumed => _cursor?.BytesConsumed ?? _bytesConsumed;

    /// <summary>Known once the file is read: its root was a chat rather than the account's export.</summary>
    public bool IsSingleChat { get; private set; }

    public async Task ReadAsync(ITelegramExportEvents events, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(events);

        using var cursor = new JsonStreamCursor(stream, bufferSize);
        _cursor = cursor;
        try
        {
            await ReadRootAsync(cursor, events, cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException ex)
        {
            throw new TelegramExportFormatException(
                _isRootOpen ? TelegramExportFormatProblem.Damaged : TelegramExportFormatProblem.NotJson, _currentChatName, ex);
        }
        finally
        {
            _bytesConsumed = cursor.BytesConsumed;
            _cursor = null;
        }
    }

    private async Task ReadRootAsync(JsonStreamCursor cursor, ITelegramExportEvents events, CancellationToken cancellationToken)
    {
        if (await cursor.ReadAsync(cancellationToken).ConfigureAwait(false) != JsonTokenType.StartObject)
            throw new TelegramExportFormatException(TelegramExportFormatProblem.NotTelegramExport);

        _isRootOpen = true;
        var hasChatSections = false;
        var rootChat = new ChatScope(this, cursor, events, isLeft: false);

        while (await cursor.ReadAsync(cancellationToken).ConfigureAwait(false) == JsonTokenType.PropertyName)
        {
            switch (cursor.PropertyName)
            {
                case "personal_information":
                    using (var owner = await cursor.ReadValueAsync(cancellationToken).ConfigureAwait(false))
                        await events.OwnerAsync(owner.RootElement, cancellationToken).ConfigureAwait(false);
                    break;
                case "chats":
                    hasChatSections = true;
                    await ReadChatSectionAsync(cursor, events, isLeft: false, cancellationToken).ConfigureAwait(false);
                    break;
                case "left_chats":
                    hasChatSections = true;
                    await ReadChatSectionAsync(cursor, events, isLeft: true, cancellationToken).ConfigureAwait(false);
                    break;
                default:
                    if (!await rootChat.TryReadPropertyAsync(cancellationToken).ConfigureAwait(false))
                        await cursor.SkipValueAsync(cancellationToken).ConfigureAwait(false);
                    break;
            }
        }

        if (rootChat.HasMessages)
        {
            IsSingleChat = true;
            await rootChat.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }
        else if (!hasChatSections)
            throw new TelegramExportFormatException(TelegramExportFormatProblem.NotTelegramExport);
    }

    private async Task ReadChatSectionAsync(
        JsonStreamCursor cursor, ITelegramExportEvents events, bool isLeft, CancellationToken cancellationToken)
    {
        if (await cursor.PeekAsync(cancellationToken).ConfigureAwait(false) != JsonTokenType.StartObject)
        {
            await cursor.SkipValueAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        await cursor.ReadAsync(cancellationToken).ConfigureAwait(false);
        while (await cursor.ReadAsync(cancellationToken).ConfigureAwait(false) == JsonTokenType.PropertyName)
        {
            if (cursor.PropertyName != "list"
                || await cursor.PeekAsync(cancellationToken).ConfigureAwait(false) != JsonTokenType.StartArray)
            {
                await cursor.SkipValueAsync(cancellationToken).ConfigureAwait(false);
                continue;
            }

            await cursor.ReadAsync(cancellationToken).ConfigureAwait(false);
            while (await cursor.PeekAsync(cancellationToken).ConfigureAwait(false) is var next && next != JsonTokenType.EndArray)
            {
                if (next == JsonTokenType.StartObject)
                    await ReadChatAsync(cursor, events, isLeft, cancellationToken).ConfigureAwait(false);
                else
                    await cursor.SkipValueAsync(cancellationToken).ConfigureAwait(false);
            }

            await cursor.ReadAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task ReadChatAsync(
        JsonStreamCursor cursor, ITelegramExportEvents events, bool isLeft, CancellationToken cancellationToken)
    {
        var chat = new ChatScope(this, cursor, events, isLeft);

        await cursor.ReadAsync(cancellationToken).ConfigureAwait(false);
        while (await cursor.ReadAsync(cancellationToken).ConfigureAwait(false) == JsonTokenType.PropertyName)
        {
            if (!await chat.TryReadPropertyAsync(cancellationToken).ConfigureAwait(false))
                await cursor.SkipValueAsync(cancellationToken).ConfigureAwait(false);
        }

        await chat.CompleteAsync(cancellationToken).ConfigureAwait(false);
    }

    private sealed class ChatScope(TelegramExportJsonReader reader, JsonStreamCursor cursor, ITelegramExportEvents events, bool isLeft)
    {
        private string? _name;
        private string? _type;
        private long? _id;
        private bool _isStarted;
        private bool _isAccepted;
        private List<JsonElement>? _heldMessages;

        public bool HasMessages { get; private set; }

        /// <returns><see langword="false"/> when the property is not the chat's own: its value is still unread.</returns>
        public async ValueTask<bool> TryReadPropertyAsync(CancellationToken cancellationToken)
        {
            switch (cursor.PropertyName)
            {
                case "name":
                    using (var name = await cursor.ReadValueAsync(cancellationToken).ConfigureAwait(false))
                        _name = name.RootElement.ValueKind == JsonValueKind.String ? name.RootElement.GetString() : null;
                    return true;
                case "type":
                    using (var type = await cursor.ReadValueAsync(cancellationToken).ConfigureAwait(false))
                        _type = type.RootElement.ValueKind == JsonValueKind.String ? type.RootElement.GetString() : null;
                    return true;
                case "id":
                    using (var id = await cursor.ReadValueAsync(cancellationToken).ConfigureAwait(false))
                        _id = id.RootElement.ValueKind == JsonValueKind.Number && id.RootElement.TryGetInt64(out var value) ? value : null;
                    return true;
                case "messages":
                    await ReadMessagesAsync(cancellationToken).ConfigureAwait(false);
                    return true;
                default:
                    return false;
            }
        }

        public async ValueTask CompleteAsync(CancellationToken cancellationToken)
        {
            if (!_isStarted)
                await BeginAsync(cancellationToken).ConfigureAwait(false);

            if (_isAccepted)
            {
                foreach (var message in _heldMessages ?? [])
                    await events.MessageAsync(message, cancellationToken).ConfigureAwait(false);

                await events.EndChatAsync(cancellationToken).ConfigureAwait(false);
            }

            reader._currentChatName = null;
        }

        private async ValueTask ReadMessagesAsync(CancellationToken cancellationToken)
        {
            HasMessages = true;
            if (await cursor.PeekAsync(cancellationToken).ConfigureAwait(false) != JsonTokenType.StartArray)
            {
                await cursor.SkipValueAsync(cancellationToken).ConfigureAwait(false);
                return;
            }

            // Telegram Desktop writes the chat's type and id first. Were they to follow the messages, nothing could
            // tell yet whether the chat is wanted, so its messages are held until the chat ends.
            var isHeaderKnown = _type is not null && _id is not null;
            if (isHeaderKnown)
            {
                await BeginAsync(cancellationToken).ConfigureAwait(false);
                if (!_isAccepted)
                {
                    await cursor.SkipValueAsync(cancellationToken).ConfigureAwait(false);
                    return;
                }
            }
            else
            {
                _heldMessages = [];
            }

            await cursor.ReadAsync(cancellationToken).ConfigureAwait(false);
            while (await cursor.PeekAsync(cancellationToken).ConfigureAwait(false) != JsonTokenType.EndArray)
            {
                using var message = await cursor.ReadValueAsync(cancellationToken).ConfigureAwait(false);
                if (_heldMessages is { } held)
                    held.Add(message.RootElement.Clone());
                else
                    await events.MessageAsync(message.RootElement, cancellationToken).ConfigureAwait(false);
            }

            await cursor.ReadAsync(cancellationToken).ConfigureAwait(false);
        }

        private async ValueTask BeginAsync(CancellationToken cancellationToken)
        {
            _isStarted = true;
            reader._currentChatName = _name;
            _isAccepted = await events.BeginChatAsync(new TelegramExportChatHeader(_name, _type, _id, isLeft), cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
