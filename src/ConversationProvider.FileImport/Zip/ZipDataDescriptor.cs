using System.Buffers.Binary;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Zip;

/// <summary>What a writer that cannot seek back leaves after an entry's data instead of filling in the entry's header.</summary>
/// <param name="Length">Of the descriptor itself, its signature included.</param>
internal readonly record struct ZipDataDescriptor(uint Crc32, long CompressedSize, long Size, int Length)
{
    private const int Crc32Length = sizeof(uint);

    /// <summary>The longest descriptor and the signature of the record after it: what has to be in sight to tell a
    /// descriptor from the same bytes inside the data.</summary>
    public const int MaxLengthWithNextSignature = ZipSignatures.Length + Crc32Length + (2 * sizeof(ulong)) + ZipSignatures.Length;

    /// <summary>Reads the descriptor that <paramref name="bytes"/> begin with. Bytes of the data that only look like
    /// one are told apart by the compressed size, which must be the length of the data passed so far, and by the
    /// record that follows: another entry or the list of contents. So the descriptors of an archive kept inside the
    /// entry do not end it.</summary>
    /// <param name="isZip64">Whether the entry's header promises sizes of eight bytes; the other width is tried too,
    /// since writers choose it by the size they ended up with.</param>
    public static ZipDataDescriptor? At(ReadOnlySpan<byte> bytes, long dataLength, bool isZip64)
    {
        if (!bytes.StartsWith(ZipSignatures.DataDescriptorBytes))
            return null;

        return ReadWithSizesOf(isZip64 ? sizeof(ulong) : sizeof(uint), bytes, dataLength)
            ?? ReadWithSizesOf(isZip64 ? sizeof(uint) : sizeof(ulong), bytes, dataLength);
    }

    private static ZipDataDescriptor? ReadWithSizesOf(int sizeLength, ReadOnlySpan<byte> bytes, long dataLength)
    {
        var length = ZipSignatures.Length + Crc32Length + (2 * sizeLength);
        if (bytes.Length < length + ZipSignatures.Length)
            return null;

        var sizes = bytes[(ZipSignatures.Length + Crc32Length)..];
        var compressedSize = ReadSize(sizes, sizeLength);
        if (compressedSize != (ulong)dataLength)
            return null;

        var size = ReadSize(sizes[sizeLength..], sizeLength);
        if (size > long.MaxValue)
            return null;

        var next = BinaryPrimitives.ReadUInt32LittleEndian(bytes[length..]);
        if (next != ZipSignatures.LocalHeader && !ZipSignatures.BeginsListOfContents(next))
            return null;

        return new ZipDataDescriptor(BinaryPrimitives.ReadUInt32LittleEndian(bytes[ZipSignatures.Length..]), dataLength, (long)size, length);
    }

    private static ulong ReadSize(ReadOnlySpan<byte> bytes, int sizeLength) =>
        sizeLength == sizeof(ulong) ? BinaryPrimitives.ReadUInt64LittleEndian(bytes) : BinaryPrimitives.ReadUInt32LittleEndian(bytes);
}
