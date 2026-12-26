using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport;

/// <summary>An id made from what an export knows a person or a chat by, when the export gives no id of its own: the
/// same in every chat and every import. Imported sessions keep these ids, so the way they are made never changes.</summary>
public static class ExportIds
{
    // Nineteen digits: longer than any id Meta gives a chat (15–17 digits), so a person never takes a chat's id.
    private const ulong FirstId = 1_000_000_000_000_000_000;
    private const ulong IdCount = 9_000_000_000_000_000_000;

    public static string Of(ReadOnlySpan<byte> key)
    {
        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(key, hash);
        var id = FirstId + (BinaryPrimitives.ReadUInt64LittleEndian(hash) % IdCount);
        return id.ToString(CultureInfo.InvariantCulture);
    }

    public static string Of(string key) => Of(Encoding.UTF8.GetBytes(key));

    /// <summary>Namesakes in one export stay apart: the first takes the id of the name, each one after it the id of the
    /// name and its place among them.</summary>
    /// <param name="place">Counted from 1.</param>
    public static string OfNamesake(string name, int place) =>
        Of(place == 1 ? name : string.Create(CultureInfo.InvariantCulture, $"{name}\n{place}"));
}
