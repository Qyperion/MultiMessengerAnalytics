using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Json;

/// <summary>Walks one JSON document of any size token by token; only a value asked for through
/// <see cref="ReadValueAsync"/> is held in memory whole.</summary>
public sealed class JsonStreamCursor : IDisposable
{
    private readonly PooledReadBuffer _buffer;
    private int _skipDepth;
    private JsonReaderState _state;

    public JsonStreamCursor(Stream stream, int initialBufferSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(initialBufferSize, 1);
        _buffer = new PooledReadBuffer(stream, initialBufferSize);
    }

    public long BytesConsumed { get; private set; }

    /// <summary>The name read by the last <see cref="ReadAsync"/> that returned a property name.</summary>
    public string? PropertyName { get; private set; }

    /// <returns><see cref="JsonTokenType.None"/> once the document has ended.</returns>
    public async ValueTask<JsonTokenType> ReadAsync(CancellationToken cancellationToken)
    {
        JsonTokenType token;
        while (!TryRead(consume: true, out token))
            await FillAsync(cancellationToken).ConfigureAwait(false);

        return token;
    }

    public async ValueTask<JsonTokenType> PeekAsync(CancellationToken cancellationToken)
    {
        JsonTokenType token;
        while (!TryRead(consume: false, out token))
            await FillAsync(cancellationToken).ConfigureAwait(false);

        return token;
    }

    /// <summary>The next value as a whole; the buffer grows until it fits. The document reads the cursor's own
    /// buffer, so it must be disposed (or cloned from) before the cursor moves again.</summary>
    public async ValueTask<JsonDocument> ReadValueAsync(CancellationToken cancellationToken)
    {
        JsonDocument? document;
        while (!TryParseValue(out document))
            await FillAsync(cancellationToken).ConfigureAwait(false);

        return document;
    }

    /// <summary>Passes over the next value without holding it, however large.</summary>
    public async ValueTask SkipValueAsync(CancellationToken cancellationToken)
    {
        _skipDepth = 0;
        while (!TrySkip())
            await FillAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Dispose() => _buffer.Dispose();

    private Utf8JsonReader NewReader() => new(_buffer.Unread, _buffer.IsEnded, _state);

    private bool TryRead(bool consume, out JsonTokenType token)
    {
        token = JsonTokenType.None;
        if (!_buffer.IsStartChecked)
            return false;

        var reader = NewReader();
        if (!reader.Read())
            return _buffer.IsEnded;

        token = reader.TokenType;
        if (!consume)
            return true;

        if (token == JsonTokenType.PropertyName)
            PropertyName = reader.GetString();
        Commit(ref reader);
        return true;
    }

    private bool TryParseValue([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out JsonDocument? document)
    {
        document = null;
        if (!_buffer.IsStartChecked)
            return false;

        // Not JsonDocument.TryParseValue: a reader resumed from a saved state reports the previous token as current,
        // which that method takes for the start of the value.
        var reader = NewReader();
        if (!reader.Read())
        {
            if (_buffer.IsEnded)
                throw new JsonException("The document ends where a value is expected.");

            return false;
        }

        var valueStart = (int)reader.TokenStartIndex;
        if (!reader.TrySkip())
            return false;

        var valueLength = (int)reader.BytesConsumed - valueStart;
        document = JsonDocument.Parse(_buffer.UnreadMemory.Slice(valueStart, valueLength));
        Commit(ref reader);
        return true;
    }

    private bool TrySkip()
    {
        if (!_buffer.IsStartChecked)
            return false;

        var reader = NewReader();
        while (reader.Read())
        {
            if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
                _skipDepth++;
            else if (reader.TokenType is JsonTokenType.EndObject or JsonTokenType.EndArray)
                _skipDepth--;

            if (_skipDepth == 0)
            {
                Commit(ref reader);
                return true;
            }
        }

        Commit(ref reader);
        if (_buffer.IsEnded)
            throw new JsonException("The document ends inside a value.");

        return false;
    }

    private void Commit(ref Utf8JsonReader reader)
    {
        var consumed = (int)reader.BytesConsumed;
        _buffer.Take(consumed);
        BytesConsumed += consumed;
        _state = reader.CurrentState;
    }

    private async ValueTask FillAsync(CancellationToken cancellationToken)
    {
        if (_buffer.IsEnded && _buffer.IsStartChecked)
            throw new JsonException("The document ends before its last value does.");

        BytesConsumed += await _buffer.FillAsync(cancellationToken).ConfigureAwait(false);
    }
}
