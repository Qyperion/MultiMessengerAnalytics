using MultiMessengerAnalytics.ConversationProvider.TelegramExport.Reading;

using System.Globalization;
using System.Text.Json;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class RecordingTelegramExportEvents : ITelegramExportEvents
{
    public Func<TelegramExportChatHeader, bool> Accepts { get; init; } = _ => true;

    public List<string> Log { get; } = [];

    public ValueTask OwnerAsync(JsonElement personalInformation, CancellationToken cancellationToken)
    {
        Log.Add($"owner {personalInformation.GetProperty("user_id").GetInt64().ToString(CultureInfo.InvariantCulture)}");
        return ValueTask.CompletedTask;
    }

    public ValueTask<bool> BeginChatAsync(TelegramExportChatHeader header, CancellationToken cancellationToken)
    {
        Log.Add($"begin {header.Type} {header.Id?.ToString(CultureInfo.InvariantCulture)} {header.Name}{(header.IsLeft ? " left" : string.Empty)}");
        return ValueTask.FromResult(Accepts(header));
    }

    public ValueTask MessageAsync(JsonElement message, CancellationToken cancellationToken)
    {
        var text = message.TryGetProperty("text", out var value) && value.ValueKind == JsonValueKind.String ? " " + value.GetString() : string.Empty;
        Log.Add($"message {message.GetProperty("id").GetInt64().ToString(CultureInfo.InvariantCulture)}{text}");
        return ValueTask.CompletedTask;
    }

    public ValueTask EndChatAsync(CancellationToken cancellationToken)
    {
        Log.Add("end");
        return ValueTask.CompletedTask;
    }
}
