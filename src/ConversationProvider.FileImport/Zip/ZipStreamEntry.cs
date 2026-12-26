using System.Buffers.Binary;
using System.IO.Compression;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Zip;

/// <summary>An entry of the archive being read; its content can be read only until the reader moves on.</summary>
public sealed class ZipStreamEntry
{
    private const int Crc32Length = 4;

    // Stays unread behind the data passed on while the data's end is not found: a descriptor may begin there.
    private const int HeldBackLength = ZipDataDescriptor.MaxLengthWithNextSignature - 1;

    private readonly ZipInput _input;
    private readonly bool _isDeflated;
    private readonly bool _hasDataDescriptor;
    private readonly bool _isZip64;
    private readonly bool _endsAtDescriptor;
    private readonly uint? _headerCrc32;

    private long _remaining;
    private long _passedLength;
    private int _knownDataLength;
    private Crc32 _storedCrc32;
    private ZipDataDescriptor? _descriptor;
    private bool _isOpened;
    private bool _isFinished;

    /// <param name="compressedSize"><see langword="null"/> when the sizes stand after the data.</param>
    /// <param name="headerCrc32">The content's checksum as the local header gives it; <see langword="null"/> when the
    /// entry has a descriptor, which carries the checksum in its stead.</param>
    internal ZipStreamEntry(
        ZipInput input, string name, bool isDeflated, long? compressedSize, long? size, uint? headerCrc32, bool hasDataDescriptor, bool isZip64)
    {
        _input = input;
        _isDeflated = isDeflated;
        _hasDataDescriptor = hasDataDescriptor;
        _isZip64 = isZip64;
        _endsAtDescriptor = compressedSize is null;
        _headerCrc32 = headerCrc32;
        _remaining = compressedSize ?? 0;
        Name = name;
        Size = size;
    }

    /// <summary>The path inside the archive, with "/" between folders.</summary>
    public string Name { get; }

    /// <summary>Not known before the data has gone by when the archive's writer left the sizes after it.</summary>
    public long? Size { get; private set; }

    /// <summary>The content, inflated; it reads only asynchronously, and only once.</summary>
    public Stream OpenRead()
    {
        if (_isOpened)
            throw new InvalidOperationException($"The entry '{Name}' is already open.");

        _isOpened = true;
        Stream data = new DataStream(this);
        var content = _isDeflated ? new DeflateStream(data, CompressionMode.Decompress) : data;
        return new ContentStream(this, content, isCheckedAtItsEnd: IsContentCheckedAtItsEnd);
    }

    // Stored data ending at a descriptor is checked as it passes, read or not; an entry with a descriptor after sizes it
    // already gave leaves no checksum to check against.
    private bool IsContentCheckedAtItsEnd => _endsAtDescriptor ? _isDeflated : _headerCrc32 is not null;

    internal async ValueTask FinishAsync(CancellationToken cancellationToken)
    {
        if (_isFinished)
            return;

        _isFinished = true;
        if (_endsAtDescriptor)
        {
            await SkipToDescriptorAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        if (_remaining > 0 && !await _input.SkipAsync(_remaining, cancellationToken).ConfigureAwait(false))
            throw new ZipFormatException(ZipFormatProblem.Truncated, Name);

        _remaining = 0;
        if (_hasDataDescriptor)
            await SkipDataDescriptorAsync(cancellationToken).ConfigureAwait(false);
    }

    private void EnsureCurrent()
    {
        if (_isFinished)
            throw new InvalidOperationException($"The archive has moved past the entry '{Name}'.");
    }

    private ValueTask<int> ReadDataAsync(Memory<byte> destination, CancellationToken cancellationToken)
    {
        if (destination.IsEmpty)
            return ValueTask.FromResult(0);

        return _endsAtDescriptor
            ? PassDataToDescriptorAsync(destination, isSkipped: false, cancellationToken)
            : ReadSizedDataAsync(destination, cancellationToken);
    }

    private async ValueTask<int> ReadSizedDataAsync(Memory<byte> destination, CancellationToken cancellationToken)
    {
        if (_remaining == 0)
            return 0;

        var length = (int)Math.Min(destination.Length, _remaining);
        var read = await _input.ReadAsync(destination[..length], cancellationToken).ConfigureAwait(false);
        if (read == 0)
            throw new ZipFormatException(ZipFormatProblem.Truncated, Name);

        _remaining -= read;
        return read;
    }

    private async ValueTask SkipToDescriptorAsync(CancellationToken cancellationToken)
    {
        while (await PassDataToDescriptorAsync(Memory<byte>.Empty, isSkipped: true, cancellationToken).ConfigureAwait(false) > 0)
        {
        }
    }

    /// <summary>Moves on through data whose length is told only after it, looking for the descriptor as it goes.</summary>
    /// <returns>0 once the descriptor is passed too.</returns>
    private async ValueTask<int> PassDataToDescriptorAsync(Memory<byte> destination, bool isSkipped, CancellationToken cancellationToken)
    {
        if (_descriptor is not null)
            return 0;

        if (_knownDataLength == 0)
        {
            var isAllThatIsLeft = !await _input
                .EnsureAsync(ZipDataDescriptor.MaxLengthWithNextSignature, cancellationToken)
                .ConfigureAwait(false);

            if (FindDescriptorOrData(_input.Peek(_input.BufferedLength), isAllThatIsLeft, out _knownDataLength) is { } descriptor)
            {
                End(descriptor);
                return 0;
            }
        }

        var length = isSkipped ? _knownDataLength : Math.Min(_knownDataLength, destination.Length);
        var data = _input.Peek(length);
        if (!_isDeflated)
            _storedCrc32.Append(data);

        if (!isSkipped)
            data.CopyTo(destination.Span);

        _input.Advance(length);
        _knownDataLength -= length;
        _passedLength += length;
        return length;
    }

    /// <param name="buffered">What has arrived of the archive from where the entry's reading stands.</param>
    /// <param name="dataLength">How much of <paramref name="buffered"/> is the entry's data for certain; more of it
    /// may follow.</param>
    /// <returns>The descriptor, when <paramref name="buffered"/> begins with it.</returns>
    private ZipDataDescriptor? FindDescriptorOrData(ReadOnlySpan<byte> buffered, bool isAllThatIsLeft, out int dataLength)
    {
        dataLength = 0;
        var searchStart = 0;
        if (buffered.StartsWith(ZipSignatures.DataDescriptorBytes))
        {
            if (ZipDataDescriptor.At(buffered, _passedLength, _isZip64) is { } descriptor)
                return descriptor;

            searchStart = 1;
        }

        var nextSignature = buffered[searchStart..].IndexOf(ZipSignatures.DataDescriptorBytes);
        if (nextSignature >= 0)
        {
            dataLength = searchStart + nextSignature;
            return null;
        }

        // An archive that ends as it should has no descriptor to find: its writer left the signature out. One that
        // breaks off never got to the descriptor.
        if (isAllThatIsLeft)
            throw new ZipFormatException(EndsAsAWholeArchive(buffered) ? ZipFormatProblem.SizeAfterData : ZipFormatProblem.Truncated, Name);

        dataLength = buffered.Length - HeldBackLength;
        return null;
    }

    private static bool EndsAsAWholeArchive(ReadOnlySpan<byte> end) =>
        end.Length >= ZipSignatures.EndOfCentralDirectoryLength
        && BinaryPrimitives.ReadUInt32LittleEndian(end[^ZipSignatures.EndOfCentralDirectoryLength..]) == ZipSignatures.EndOfCentralDirectory;

    private void End(ZipDataDescriptor descriptor)
    {
        // Stored data is the content itself, so its checksum is known whether or not anyone read it.
        if (!_isDeflated && (descriptor.Size != descriptor.CompressedSize || descriptor.Crc32 != _storedCrc32.Value))
            throw new ZipFormatException(ZipFormatProblem.Corrupt, Name);

        _input.Advance(descriptor.Length);
        _descriptor = descriptor;
        Size = descriptor.Size;
    }

    // The inflater stops where its own data ends; what the archive says of the content stands after that, unless the
    // header said it before the data.
    private async ValueTask CheckContentAsync(uint crc32, long length, CancellationToken cancellationToken)
    {
        if (!_endsAtDescriptor)
        {
            if (crc32 != _headerCrc32 || length != Size)
                throw new ZipFormatException(ZipFormatProblem.Corrupt, Name);

            return;
        }

        await SkipToDescriptorAsync(cancellationToken).ConfigureAwait(false);
        if (_descriptor is { } descriptor && (descriptor.Crc32 != crc32 || descriptor.Size != length))
            throw new ZipFormatException(ZipFormatProblem.Corrupt, Name);
    }

    // After data of a known length the descriptor's own signature is optional; its sizes are eight bytes each in a
    // zip64 entry.
    private async ValueTask SkipDataDescriptorAsync(CancellationToken cancellationToken)
    {
        if (!await _input.EnsureAsync(ZipSignatures.Length, cancellationToken).ConfigureAwait(false))
            throw new ZipFormatException(ZipFormatProblem.Truncated, Name);

        if (BinaryPrimitives.ReadUInt32LittleEndian(_input.Peek(ZipSignatures.Length)) == ZipSignatures.DataDescriptor)
            _input.Advance(ZipSignatures.Length);

        var length = Crc32Length + (2 * (_isZip64 ? sizeof(ulong) : sizeof(uint)));
        if (!await _input.SkipAsync(length, cancellationToken).ConfigureAwait(false))
            throw new ZipFormatException(ZipFormatProblem.Truncated, Name);
    }

    private sealed class DataStream(ZipStreamEntry entry) : ForwardOnlyReadStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            entry.ReadDataAsync(buffer, cancellationToken);
    }

    /// <param name="isCheckedAtItsEnd">Whether the content, once read whole, is held against the checksum and the size
    /// the archive gives for it.</param>
    private sealed class ContentStream(ZipStreamEntry entry, Stream content, bool isCheckedAtItsEnd) : ForwardOnlyReadStream
    {
        private Crc32 _crc32;
        private long _length;
        private bool _isChecked = !isCheckedAtItsEnd;

        // The inflater keeps data it has taken in, so the check cannot wait for the archive to be read.
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            entry.EnsureCurrent();
            try
            {
                var read = await content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (_isChecked)
                    return read;

                if (read > 0)
                {
                    _crc32.Append(buffer.Span[..read]);
                    _length += read;
                }
                else if (!buffer.IsEmpty)
                {
                    _isChecked = true;
                    await entry.CheckContentAsync(_crc32.Value, _length, cancellationToken).ConfigureAwait(false);
                }

                return read;
            }
            catch (InvalidDataException ex)
            {
                throw new ZipFormatException(ZipFormatProblem.Corrupt, entry.Name, ex);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                content.Dispose();

            base.Dispose(disposing);
        }
    }
}
