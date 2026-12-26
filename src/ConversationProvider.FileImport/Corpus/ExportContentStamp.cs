using System.Security.Cryptography;
using System.Text;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

/// <summary>A chat's stamp, made of its pages as stored. What a chat lists of its own is part of its content: the same
/// messages read anew may tell more, and the chat is then not unchanged. A chat that lists nothing keeps the stamp of
/// its messages alone.</summary>
internal static class ExportContentStamp
{
    /// <param name="pageDigests">Oldest first.</param>
    public static string Of(IEnumerable<byte[]> pageDigests, ProviderData? data)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var digest in pageDigests)
            hash.AppendData(digest);

        if (data is { } listed)
            hash.AppendData(BitConverter.GetBytes((long)listed));

        return HexOf(hash);
    }

    /// <summary>Of a chat made of other chats' stamps, so it stays the same while none of them changes.</summary>
    /// <returns>Null when one of them has none.</returns>
    public static string? OfStamps(IEnumerable<string?> stamps)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var stamp in stamps)
        {
            if (stamp is null)
                return null;

            hash.AppendData(Encoding.UTF8.GetBytes(stamp));
            hash.AppendData([0]);
        }

        return HexOf(hash);
    }

    private static string HexOf(IncrementalHash hash) => Convert.ToHexStringLower(hash.GetHashAndReset(), 0, 16);
}
