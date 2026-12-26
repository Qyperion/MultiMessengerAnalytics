using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;

using System.Globalization;
using System.Text.Json;

namespace MultiMessengerAnalytics.ConversationProvider.Signal.Reading;

/// <summary>The reads of the export's JSON its format needs beyond <see cref="JsonElementReads"/>. A value the format
/// leaves at its default is not written at all, so a missing number is zero and a missing flag is false.</summary>
internal static class SignalJson
{
    private static readonly ulong MaxUnixMilliseconds = (ulong)DateTimeOffset.MaxValue.ToUnixTimeMilliseconds();

    extension(JsonElement element)
    {
        /// <summary>A value of an enum, by its name. The exporter before libsignal 0.88.3 wrote a value it did not know
        /// as its number: that comes as its digits, so it reads as a value unknown, not as one left out.</summary>
        public string? EnumOf(string name) => element.Of(name) switch
        {
            { ValueKind: JsonValueKind.String } value => value.GetString(),
            { ValueKind: JsonValueKind.Number } value => value.GetRawText(),
            _ => null,
        };

        /// <summary>The exporter writes a 64-bit number as a string; Signal's own test copies also as a number.</summary>
        public ulong? UInt64Of(string name) => element.Of(name) switch
        {
            { ValueKind: JsonValueKind.Number } value when value.TryGetUInt64(out var number) => number,
            { ValueKind: JsonValueKind.String } value
                when ulong.TryParse(value.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) => number,
            _ => null,
        };

        /// <summary>A moment in milliseconds since the Unix epoch, within what a date holds.</summary>
        public long? MillisecondsOf(string name) =>
            element.UInt64Of(name) is { } value && value <= MaxUnixMilliseconds ? (long)value : null;

        public double? DoubleOrDigitsOf(string name) => element.Of(name) switch
        {
            { ValueKind: JsonValueKind.Number } value when value.TryGetDouble(out var number) => number,
            { ValueKind: JsonValueKind.String } value
                when double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) => number,
            _ => null,
        };

        /// <summary>Bytes are written in base64; an account id is sixteen of them.</summary>
        public byte[]? BytesOf(string name)
        {
            if (element.StringOf(name) is not { Length: > 0 } text)
                return null;

            var bytes = new byte[(text.Length * 3 / 4) + 3];
            return Convert.TryFromBase64String(text, bytes, out var written) && written > 0 ? bytes[..written] : null;
        }

        /// <summary>The first key of the object: what a record or a choice of the format is.</summary>
        public string? FirstKey()
        {
            if (element.ValueKind != JsonValueKind.Object)
                return null;

            using var properties = element.EnumerateObject();
            return properties.MoveNext() ? properties.Current.Name : null;
        }
    }
}
