using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Json;

/// <summary>Lenient reads of an export's JSON: the formats are undocumented, so a missing field, or one of another type
/// than expected, is absent data, not an error.</summary>
public static class JsonElementReads
{
    extension(JsonElement element)
    {
        public JsonElement? Of(string name) =>
            element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value : null;

        public bool Has(string name) => element.Of(name) is not null;

        public JsonElement? ObjectOf(string name) => element.Of(name) is { ValueKind: JsonValueKind.Object } value ? value : null;

        public string? StringOf(string name) => element.Of(name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

        public long? Int64Of(string name) =>
            element.Of(name) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt64(out var number) ? number : null;

        public double? DoubleOf(string name) =>
            element.Of(name) is { ValueKind: JsonValueKind.Number } value && value.TryGetDouble(out var number) ? number : null;

        public bool IsTrue(string name) => element.Of(name) is { ValueKind: JsonValueKind.True };

        public IEnumerable<JsonElement> ItemsOf(string name) =>
            element.Of(name) is { ValueKind: JsonValueKind.Array } array ? array.EnumerateArray() : [];

        /// <summary>Adds each key of the object outside <paramref name="known"/> to <paramref name="unknownKeys"/>, after
        /// <paramref name="prefix"/>: what the reader read past, so a real export tells what it is yet to learn.</summary>
        public void NoteUnknownKeys(IReadOnlySet<string> known, string prefix, ISet<string> unknownKeys)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (!known.Contains(property.Name))
                    unknownKeys.Add(prefix + property.Name);
            }
        }
    }
}
