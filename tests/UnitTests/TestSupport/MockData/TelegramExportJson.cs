using System.Globalization;
using System.Text;
using System.Text.Json;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

/// <summary>Hand-written files in the shape Telegram Desktop exports; every name and id is made up.</summary>
internal static class TelegramExportJson
{
    public const long OwnerId = 1001;
    public const long PartnerId = 2002;

    public const string Owner = """
        { "user_id": 1001, "first_name": "Olive", "last_name": "Owner", "phone_number": "+00 12 345 67 89", "username": "@olive" }
        """;

    public static string Full(string chats, string? owner = Owner, string leftChats = "") => $$"""
        {
         "about": "Here is the data you requested.",
         {{(owner is null ? string.Empty : $"\"personal_information\": {owner},")}}
         "sessions": { "about": "...", "list": [ { "device_model": "PC", "nested": [ [ 1, 2 ], { "deep": {} } ] } ] },
         "chats": { "about": "...", "list": [ {{chats}} ] },
         "left_chats": { "about": "...", "list": [ {{leftChats}} ] }
        }
        """;

    public static string Chat(string type, long id, string? name, params string[] messages) => $$"""
        { {{(name is null ? string.Empty : $"\"name\": {Quote(name)},")}} "type": "{{type}}", "id": {{Number(id)}}, "messages": [ {{string.Join(",", messages)}} ] }
        """;

    public static string Message(long id, long fromUserId, string? from = "Someone", string extra = "", long unixTime = 1_700_000_000) => $$"""
        { "id": {{Number(id)}}, "type": "message", "date": "2023-11-15T00:13:20", "date_unixtime": "{{Number(unixTime + id)}}",
          "from": {{(from is null ? "null" : Quote(from))}}, "from_id": "user{{Number(fromUserId)}}"{{(extra.Length == 0 ? string.Empty : ", " + extra)}} }
        """;

    public static string Service(long id, string action, long? actorUserId, string? actor = "Someone", string extra = "", long unixTime = 1_700_000_000) => $$"""
        { "id": {{Number(id)}}, "type": "service", "date": "2023-11-15T00:13:20", "date_unixtime": "{{Number(unixTime + id)}}",
          {{(actorUserId is { } actorId ? $"\"actor\": {(actor is null ? "null" : Quote(actor))}, \"actor_id\": \"user{Number(actorId)}\"," : string.Empty)}}
          "action": "{{action}}"{{(extra.Length == 0 ? string.Empty : ", " + extra)}}, "text": "", "text_entities": [] }
        """;

    /// <summary>Messages the owner and the partner write in turn, each saying its own id.</summary>
    public static string[] Messages(int count, long firstId = 1, long idStep = 1) =>
        [.. Enumerable.Range(0, count).Select(index =>
        {
            var id = firstId + (index * idStep);
            return index % 2 == 0
                ? Message(id, OwnerId, "Olive Owner", Text($"message {Number(id)}"))
                : Message(id, PartnerId, "Pat Partner", Text($"message {Number(id)}"));
        })];

    public static string Text(string text) => $"\"text\": {Quote(text)}";

    public static string Post(long id, long channelId, string channelName = "Daily News") => $$"""
        { "id": {{Number(id)}}, "type": "message", "date_unixtime": "{{Number(1_700_000_000 + id)}}", "from": {{Quote(channelName)}},
          "from_id": "channel{{Number(channelId)}}", "text": "post {{Number(id)}}" }
        """;

    public static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    public static MemoryStream Stream(string json) => new(Encoding.UTF8.GetBytes(json));

    private static string Quote(string value) => JsonSerializer.Serialize(value);

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
