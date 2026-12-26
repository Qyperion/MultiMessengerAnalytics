using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

/// <summary>Archives made in memory, and streams that hand them over the way an upload does.</summary>
internal static class ZipArchives
{
    public const int MethodOffset = 8;
    public const int FlagsOffset = 6;
    public const int CrcOffset = 14;

    public const ushort SizesAfterDataFlag = 1 << 3;

    private const uint LocalHeaderSignature = 0x04034b50;
    private const uint DataDescriptorSignature = 0x08074b50;
    private const uint EndOfCentralDirectorySignature = 0x06054b50;
    private const int EndOfCentralDirectoryLength = 22;

    public static ReadOnlySpan<byte> DataDescriptorSignatureBytes => "PK\x07\x08"u8;

    public static byte[] Build(CompressionLevel level, params (string Name, string Content)[] entries) =>
        BuildFromBytes(level, Utf8(entries));

    public static byte[] BuildFromBytes(CompressionLevel level, params (string Name, byte[] Content)[] entries)
    {
        using var buffer = new MemoryStream();
        Write(buffer, level, entries);
        return buffer.ToArray();
    }

    /// <summary>Written where the archive cannot seek back, so each entry's sizes follow its data.</summary>
    public static byte[] BuildUnseekable(CompressionLevel level, params (string Name, string Content)[] entries) =>
        BuildUnseekableFromBytes(level, Utf8(entries));

    /// <summary>Written where the archive cannot seek back, so each entry's sizes follow its data.</summary>
    public static byte[] BuildUnseekableFromBytes(CompressionLevel level, params (string Name, byte[] Content)[] entries)
    {
        using var buffer = new MemoryStream();
        using (var unseekable = new UnseekableWriteStream(buffer))
            Write(unseekable, level, entries);

        return buffer.ToArray();
    }

    /// <summary>One stored entry with its sizes after the data, written by hand so the descriptor can take the shapes
    /// the library never writes.</summary>
    /// <param name="hasZip64Sizes">Sizes of eight bytes each, promised by a zip64 field in the entry's header.</param>
    public static byte[] BuildWithDescriptor(string name, byte[] data, bool hasSignature = true, bool hasZip64Sizes = false)
    {
        var nameBytes = Encoding.ASCII.GetBytes(name);
        const int zip64FieldLength = 4 + 16;

        using var buffer = new MemoryStream();
        Span<byte> header = stackalloc byte[30];
        BinaryPrimitives.WriteUInt32LittleEndian(header, LocalHeaderSignature);
        BinaryPrimitives.WriteUInt16LittleEndian(header[4..], (ushort)(hasZip64Sizes ? 45 : 20));
        BinaryPrimitives.WriteUInt16LittleEndian(header[FlagsOffset..], SizesAfterDataFlag);
        BinaryPrimitives.WriteUInt32LittleEndian(header[18..], hasZip64Sizes ? uint.MaxValue : 0);
        BinaryPrimitives.WriteUInt32LittleEndian(header[22..], hasZip64Sizes ? uint.MaxValue : 0);
        BinaryPrimitives.WriteUInt16LittleEndian(header[26..], (ushort)nameBytes.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(header[28..], (ushort)(hasZip64Sizes ? zip64FieldLength : 0));
        buffer.Write(header);
        buffer.Write(nameBytes);

        if (hasZip64Sizes)
        {
            Span<byte> zip64 = stackalloc byte[zip64FieldLength];
            BinaryPrimitives.WriteUInt16LittleEndian(zip64, 0x0001);
            BinaryPrimitives.WriteUInt16LittleEndian(zip64[2..], 16);
            buffer.Write(zip64);
        }

        buffer.Write(data);

        Span<byte> descriptor = stackalloc byte[24];
        var written = 0;
        if (hasSignature)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(descriptor, DataDescriptorSignature);
            written += 4;
        }

        BinaryPrimitives.WriteUInt32LittleEndian(descriptor[written..], Crc32Of(data));
        written += 4;
        for (var size = 0; size < 2; size++)
        {
            if (hasZip64Sizes)
                BinaryPrimitives.WriteUInt64LittleEndian(descriptor[written..], (ulong)data.Length);
            else
                BinaryPrimitives.WriteUInt32LittleEndian(descriptor[written..], (uint)data.Length);

            written += hasZip64Sizes ? 8 : 4;
        }

        buffer.Write(descriptor[..written]);

        Span<byte> endOfCentralDirectory = stackalloc byte[EndOfCentralDirectoryLength];
        BinaryPrimitives.WriteUInt32LittleEndian(endOfCentralDirectory, EndOfCentralDirectorySignature);
        buffer.Write(endOfCentralDirectory);
        return buffer.ToArray();
    }

    /// <summary>The entries of <paramref name="first"/>, then all of <paramref name="second"/>: enough of an archive
    /// for a reader that never looks at the list of contents.</summary>
    public static byte[] Join(byte[] first, byte[] second) => [.. first.AsSpan(0, ListOfContentsOffset(first)), .. second];

    /// <summary>Where the entries end, in an archive without a comment.</summary>
    public static int ListOfContentsOffset(byte[] archive) =>
        (int)BinaryPrimitives.ReadUInt32LittleEndian(archive.AsSpan(archive.Length - EndOfCentralDirectoryLength + 16));

    /// <summary>One stored entry whose sizes stand in a zip64 field, as in an archive of an entry over 4 GB.</summary>
    public static byte[] BuildZip64(string name, string content)
    {
        var nameBytes = Encoding.ASCII.GetBytes(name);
        var data = Encoding.UTF8.GetBytes(content);
        const int zip64FieldLength = 4 + 16;

        using var buffer = new MemoryStream();
        Span<byte> header = stackalloc byte[30];
        BinaryPrimitives.WriteUInt32LittleEndian(header, LocalHeaderSignature);
        BinaryPrimitives.WriteUInt16LittleEndian(header[4..], 45);
        BinaryPrimitives.WriteUInt32LittleEndian(header[CrcOffset..], Crc32Of(data));
        BinaryPrimitives.WriteUInt32LittleEndian(header[18..], uint.MaxValue);
        BinaryPrimitives.WriteUInt32LittleEndian(header[22..], uint.MaxValue);
        BinaryPrimitives.WriteUInt16LittleEndian(header[26..], (ushort)nameBytes.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(header[28..], zip64FieldLength);
        buffer.Write(header);
        buffer.Write(nameBytes);

        Span<byte> zip64 = stackalloc byte[zip64FieldLength];
        BinaryPrimitives.WriteUInt16LittleEndian(zip64, 0x0001);
        BinaryPrimitives.WriteUInt16LittleEndian(zip64[2..], 16);
        BinaryPrimitives.WriteUInt64LittleEndian(zip64[4..], (ulong)data.Length);
        BinaryPrimitives.WriteUInt64LittleEndian(zip64[12..], (ulong)data.Length);
        buffer.Write(zip64);
        buffer.Write(data);

        Span<byte> endOfCentralDirectory = stackalloc byte[EndOfCentralDirectoryLength];
        BinaryPrimitives.WriteUInt32LittleEndian(endOfCentralDirectory, EndOfCentralDirectorySignature);
        buffer.Write(endOfCentralDirectory);
        return buffer.ToArray();
    }

    public static ushort MethodOfFirstEntry(byte[] archive) => BinaryPrimitives.ReadUInt16LittleEndian(archive.AsSpan(MethodOffset));

    public static ushort FlagsOfFirstEntry(byte[] archive) => BinaryPrimitives.ReadUInt16LittleEndian(archive.AsSpan(FlagsOffset));

    // Bit by bit, so it shares nothing with the reader's own.
    public static uint Crc32Of(ReadOnlySpan<byte> data)
    {
        var crc = uint.MaxValue;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
        }

        return ~crc;
    }

    public static Stream Upload(byte[] archive, int bytesPerRead = 97) => new TricklingStream(archive, bytesPerRead);

    private static (string Name, byte[] Content)[] Utf8((string Name, string Content)[] entries) =>
        [.. entries.Select(entry => (entry.Name, Encoding.UTF8.GetBytes(entry.Content)))];

    private static void Write(Stream target, CompressionLevel level, (string Name, byte[] Content)[] entries)
    {
        using var archive = new ZipArchive(target, ZipArchiveMode.Create, leaveOpen: true);
        foreach (var (name, content) in entries)
        {
            using var entry = archive.CreateEntry(name, level).Open();
            entry.Write(content);
        }
    }

    private sealed class UnseekableWriteStream(Stream inner) : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => inner.Position;
            set => throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);

        public override void Flush() => inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
