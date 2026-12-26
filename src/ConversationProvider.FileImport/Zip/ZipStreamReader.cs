using System.Buffers.Binary;
using System.Text;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Zip;

/// <summary>Reads a ZIP archive front to back as it arrives, each entry by its local header, and stops at the list of
/// contents at the archive's end, which it never needs. An entry whose sizes stand after its data, as a writer that
/// cannot seek back leaves them, ends where its descriptor is found, so the descriptor has to carry its signature.</summary>
public sealed class ZipStreamReader(Stream stream)
{
    // Holds a whole entry name or extra field, each at most 65 535 bytes, at once.
    private const int BufferSize = 128 * 1024;

    private const int LocalHeaderLength = 30;

    private const ushort EncryptedFlag = 1 << 0;
    private const ushort DataDescriptorFlag = 1 << 3;
    private const ushort Utf8NameFlag = 1 << 11;

    private const ushort StoredMethod = 0;
    private const ushort DeflateMethod = 8;

    private const ushort Zip64ExtraFieldId = 0x0001;
    private const uint Zip64SizeMarker = uint.MaxValue;

    private readonly ZipInput _input = new(stream, BufferSize);
    private ZipStreamEntry? _entry;
    private bool _isStarted;
    private bool _isAtEnd;

    /// <summary>Of the archive, including entries skipped unread.</summary>
    public long BytesRead => _input.Position;

    /// <summary>Whether a file starting so is a ZIP archive: its first entry, or the list of contents of an empty one.</summary>
    public static bool BeginsArchive(ReadOnlySpan<byte> start) =>
        start.Length >= ZipSignatures.Length
        && BinaryPrimitives.ReadUInt32LittleEndian(start) is ZipSignatures.LocalHeader or ZipSignatures.EndOfCentralDirectory;

    /// <summary>Leaves the entry before it, read or not.</summary>
    /// <returns><see langword="null"/> once the entries end.</returns>
    public async ValueTask<ZipStreamEntry?> ReadNextEntryAsync(CancellationToken cancellationToken = default)
    {
        if (_entry is { } previous)
        {
            _entry = null;
            await previous.FinishAsync(cancellationToken).ConfigureAwait(false);
        }

        if (_isAtEnd)
            return null;

        var isFirst = !_isStarted;
        _isStarted = true;
        if (!await _input.EnsureAsync(ZipSignatures.Length, cancellationToken).ConfigureAwait(false))
            throw new ZipFormatException(isFirst ? ZipFormatProblem.NotZip : ZipFormatProblem.Truncated);

        var signature = BinaryPrimitives.ReadUInt32LittleEndian(_input.Peek(ZipSignatures.Length));
        if (signature == ZipSignatures.LocalHeader)
        {
            _entry = await ReadLocalHeaderAsync(cancellationToken).ConfigureAwait(false);
            return _entry;
        }

        if (!ZipSignatures.BeginsListOfContents(signature))
            throw new ZipFormatException(isFirst ? ZipFormatProblem.NotZip : ZipFormatProblem.Corrupt);

        _isAtEnd = true;
        return null;
    }

    /// <summary>Takes in the rest of the archive unread, so all of it has arrived.</summary>
    public async Task SkipToEndAsync(CancellationToken cancellationToken = default)
    {
        if (_entry is { } previous)
        {
            _entry = null;
            await previous.FinishAsync(cancellationToken).ConfigureAwait(false);
        }

        _isAtEnd = true;
        await _input.SkipAsync(long.MaxValue, cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<ZipStreamEntry> ReadLocalHeaderAsync(CancellationToken cancellationToken)
    {
        if (!await _input.EnsureAsync(LocalHeaderLength, cancellationToken).ConfigureAwait(false))
            throw new ZipFormatException(ZipFormatProblem.Truncated);

        var header = ReadHeader(_input.Peek(LocalHeaderLength));
        _input.Advance(LocalHeaderLength);

        if (!await _input.EnsureAsync(header.NameLength, cancellationToken).ConfigureAwait(false))
            throw new ZipFormatException(ZipFormatProblem.Truncated);

        var nameEncoding = (header.Flags & Utf8NameFlag) != 0 ? Encoding.UTF8 : Encoding.ASCII;
        var name = nameEncoding.GetString(_input.Peek(header.NameLength));
        _input.Advance(header.NameLength);

        if (!await _input.EnsureAsync(header.ExtraLength, cancellationToken).ConfigureAwait(false))
            throw new ZipFormatException(ZipFormatProblem.Truncated, name);

        var isZip64 = header.CompressedSize == Zip64SizeMarker || header.Size == Zip64SizeMarker;
        var (size, compressedSize) = isZip64
            ? ReadZip64Sizes(_input.Peek(header.ExtraLength), header.Size, header.CompressedSize, name)
            : (header.Size, header.CompressedSize);
        _input.Advance(header.ExtraLength);

        if ((header.Flags & EncryptedFlag) != 0)
            throw new ZipFormatException(ZipFormatProblem.Encrypted, name);

        if (header.Method is not (StoredMethod or DeflateMethod))
            throw new ZipFormatException(ZipFormatProblem.UnsupportedCompression, name);

        // A writer that cannot seek back leaves the sizes zero and writes them after the data. Only a folder is known
        // to be empty.
        var hasDataDescriptor = (header.Flags & DataDescriptorFlag) != 0;
        var hasSizesAfterData = hasDataDescriptor && compressedSize == 0 && !name.EndsWith('/');

        return new ZipStreamEntry(
            _input, name, header.Method == DeflateMethod, hasSizesAfterData ? null : compressedSize, hasSizesAfterData ? null : size,
            hasDataDescriptor ? null : header.Crc32, hasDataDescriptor, isZip64);
    }

    private static LocalHeader ReadHeader(ReadOnlySpan<byte> header) => new(
        Flags: BinaryPrimitives.ReadUInt16LittleEndian(header[6..]),
        Method: BinaryPrimitives.ReadUInt16LittleEndian(header[8..]),
        Crc32: BinaryPrimitives.ReadUInt32LittleEndian(header[14..]),
        CompressedSize: BinaryPrimitives.ReadUInt32LittleEndian(header[18..]),
        Size: BinaryPrimitives.ReadUInt32LittleEndian(header[22..]),
        NameLength: BinaryPrimitives.ReadUInt16LittleEndian(header[26..]),
        ExtraLength: BinaryPrimitives.ReadUInt16LittleEndian(header[28..]));

    // The zip64 field holds only the sizes the header marks as too large, the uncompressed one first.
    private static (long Size, long CompressedSize) ReadZip64Sizes(ReadOnlySpan<byte> extra, long size, long compressedSize, string name)
    {
        while (extra.Length >= 4)
        {
            var id = BinaryPrimitives.ReadUInt16LittleEndian(extra);
            var length = BinaryPrimitives.ReadUInt16LittleEndian(extra[2..]);
            if (extra.Length < 4 + length)
                break;

            var data = extra.Slice(4, length);
            if (id != Zip64ExtraFieldId)
            {
                extra = extra[(4 + length)..];
                continue;
            }

            if (size == Zip64SizeMarker)
                size = ReadZip64Size(ref data, name);

            if (compressedSize == Zip64SizeMarker)
                compressedSize = ReadZip64Size(ref data, name);

            return (size, compressedSize);
        }

        throw new ZipFormatException(ZipFormatProblem.Corrupt, name);
    }

    private static long ReadZip64Size(ref ReadOnlySpan<byte> data, string name)
    {
        if (data.Length < sizeof(ulong))
            throw new ZipFormatException(ZipFormatProblem.Corrupt, name);

        var value = BinaryPrimitives.ReadUInt64LittleEndian(data);
        if (value > long.MaxValue)
            throw new ZipFormatException(ZipFormatProblem.Corrupt, name);

        data = data[sizeof(ulong)..];
        return (long)value;
    }

    private readonly record struct LocalHeader(ushort Flags, ushort Method, uint Crc32, long CompressedSize, long Size, int NameLength, int ExtraLength);
}
