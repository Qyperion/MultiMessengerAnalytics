using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;

using System.Globalization;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.TelegramExport.Mapping;

internal static class JsonElementExtensions
{
    extension(JsonElement element)
    {
        /// <summary>Telegram Desktop writes some numbers as strings (<c>date_unixtime</c>, document ids).</summary>
        public long? Int64OrDigitsOf(string name) => element.Of(name) switch
        {
            { ValueKind: JsonValueKind.Number } value when value.TryGetInt64(out var number) => number,
            { ValueKind: JsonValueKind.String } value
                when long.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) => number,
            _ => null,
        };
    }
}
