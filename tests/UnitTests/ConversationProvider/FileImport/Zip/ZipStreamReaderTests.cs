using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Zip;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport.Zip;

public class ZipStreamReaderTests
{
    private const ushort StoredMethod = 0;
    private const ushort DeflateMethod = 8;

    private static readonly (string Name, string Content)[] Entries =
    [
        ("messages/inbox/pat_1001/message_1.json", """{ "title": "Pat" }"""),
        ("messages/inbox/pat_1001/photos/1.jpg", new string('x', 70_000)),
        ("personal_information/personal_information.json", """{ "profile_user": [] }"""),
    ];

    private static async Task<List<(string Name, string? Content)>> ReadAllAsync(byte[] archive, Func<string, bool> reads)
    {
        var reader = new ZipStreamReader(ZipArchives.Upload(archive));
        var entries = new List<(string Name, string? Content)>();
        while (await reader.ReadNextEntryAsync(TestContext.Current.CancellationToken) is { } entry)
        {
            if (!reads(entry.Name))
            {
                entries.Add((entry.Name, null));
                continue;
            }

            await using var content = entry.OpenRead();
            using var text = new StreamReader(content, Encoding.UTF8);
            entries.Add((entry.Name, await text.ReadToEndAsync(TestContext.Current.CancellationToken)));
        }

        return entries;
    }

    private static async Task<List<(string Name, byte[]? Content)>> ReadAllBytesAsync(byte[] archive, Func<string, bool> reads)
    {
        var reader = new ZipStreamReader(ZipArchives.Upload(archive));
        var entries = new List<(string Name, byte[]? Content)>();
        while (await reader.ReadNextEntryAsync(TestContext.Current.CancellationToken) is { } entry)
        {
            if (!reads(entry.Name))
            {
                entries.Add((entry.Name, null));
                continue;
            }

            await using var content = entry.OpenRead();
            using var copy = new MemoryStream();
            await content.CopyToAsync(copy, TestContext.Current.CancellationToken);
            entries.Add((entry.Name, copy.ToArray()));
        }

        return entries;
    }

    private static async Task<ZipFormatException> RejectionOfAsync(byte[] archive, bool readsEntries = true) =>
        (await FluentActions.Awaiting(() => ReadAllAsync(archive, _ => readsEntries)).Should().ThrowAsync<ZipFormatException>()).Which;

    private static byte[] Build(bool sizesAfterData, CompressionLevel level, params (string Name, string Content)[] entries) =>
        sizesAfterData ? ZipArchives.BuildUnseekable(level, entries) : ZipArchives.Build(level, entries);

    /// <summary>Bytes of an entry's data that read as the descriptor ending it.</summary>
    private static byte[] DescriptorLookalike(int compressedSize, ReadOnlySpan<byte> next)
    {
        var lookalike = new byte[16 + next.Length];
        ZipArchives.DataDescriptorSignatureBytes.CopyTo(lookalike);
        BinaryPrimitives.WriteUInt32LittleEndian(lookalike.AsSpan(8), (uint)compressedSize);
        BinaryPrimitives.WriteUInt32LittleEndian(lookalike.AsSpan(12), (uint)compressedSize);
        next.CopyTo(lookalike.AsSpan(16));
        return lookalike;
    }

    [Theory]
    [InlineData(CompressionLevel.NoCompression, StoredMethod)]
    [InlineData(CompressionLevel.Optimal, DeflateMethod)]
    public async Task ReadNextEntryAsync_GoesThroughTheEntriesInOrder_ReadingOrSkippingEach(CompressionLevel level, ushort method)
    {
        // Arrange
        var archive = ZipArchives.Build(level, Entries);
        ZipArchives.MethodOfFirstEntry(archive).Should().Be(method);

        // Act
        var entries = await ReadAllAsync(archive, name => name.EndsWith(".json", StringComparison.Ordinal));

        // Assert
        entries.Should().Equal(
            (Entries[0].Name, Entries[0].Content),
            (Entries[1].Name, null),
            (Entries[2].Name, Entries[2].Content));
    }

    [Theory]
    [InlineData(false, CompressionLevel.Optimal)]
    [InlineData(true, CompressionLevel.Optimal)]
    [InlineData(true, CompressionLevel.NoCompression)]
    public async Task ReadNextEntryAsync_AfterPartOfAnEntry_ReadsOnFromTheNextOne(bool sizesAfterData, CompressionLevel level)
    {
        // Arrange
        var reader = new ZipStreamReader(ZipArchives.Upload(Build(sizesAfterData, level, Entries)));
        var cancellationToken = TestContext.Current.CancellationToken;
        await reader.ReadNextEntryAsync(cancellationToken);
        var photo = await reader.ReadNextEntryAsync(cancellationToken);
        var content = photo!.OpenRead();
        await content.ReadExactlyAsync(new byte[10], cancellationToken);

        // Act
        var next = await reader.ReadNextEntryAsync(cancellationToken);

        // Assert
        next!.Name.Should().Be(Entries[2].Name);
        await FluentActions.Awaiting(() => content.ReadAsync(new byte[10], cancellationToken).AsTask())
            .Should().ThrowAsync<InvalidOperationException>("the archive has moved past the photo");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BytesRead_CountsTheArchive_SkippedEntriesIncluded(bool sizesAfterData)
    {
        // Arrange
        var archive = Build(sizesAfterData, CompressionLevel.NoCompression, Entries);
        var reader = new ZipStreamReader(ZipArchives.Upload(archive));
        var cancellationToken = TestContext.Current.CancellationToken;
        await reader.ReadNextEntryAsync(cancellationToken);
        await reader.ReadNextEntryAsync(cancellationToken);
        var beforeThePhoto = reader.BytesRead;

        // Act
        await reader.ReadNextEntryAsync(cancellationToken);
        var afterThePhoto = reader.BytesRead;
        await reader.SkipToEndAsync(cancellationToken);

        // Assert
        (afterThePhoto - beforeThePhoto).Should().BeGreaterThan(70_000);
        reader.BytesRead.Should().Be(archive.Length);
    }

    [Fact]
    public async Task ReadNextEntryAsync_NameFlaggedAsUtf8_ReadsItAsUtf8()
    {
        // Arrange
        var archive = ZipArchives.Build(CompressionLevel.Optimal, ("повідомлення/чат.json", "{}"));

        // Act
        var entries = await ReadAllAsync(archive, _ => true);

        // Assert
        entries.Should().Equal(("повідомлення/чат.json", "{}"));
    }

    [Fact]
    public async Task ReadNextEntryAsync_SizesInAZip64Field_ReadsTheEntry()
    {
        // Act
        var entries = await ReadAllAsync(ZipArchives.BuildZip64("big.json", """{ "large": true }"""), _ => true);

        // Assert
        entries.Should().Equal(("big.json", """{ "large": true }"""));
    }

    [Fact]
    public async Task ReadNextEntryAsync_EmptyArchive_HasNoEntries()
    {
        // Act
        var entries = await ReadAllAsync(ZipArchives.Build(CompressionLevel.Optimal), _ => true);

        // Assert
        entries.Should().BeEmpty();
    }

    [Theory]
    [InlineData(CompressionLevel.NoCompression, StoredMethod)]
    [InlineData(CompressionLevel.Optimal, DeflateMethod)]
    public async Task ReadNextEntryAsync_SizesOnlyAfterTheData_FindsWhereEachEntryEnds(CompressionLevel level, ushort method)
    {
        // Arrange
        var archive = ZipArchives.BuildUnseekable(level, Entries);
        ZipArchives.MethodOfFirstEntry(archive).Should().Be(method);
        (ZipArchives.FlagsOfFirstEntry(archive) & ZipArchives.SizesAfterDataFlag).Should().NotBe(0);

        // Act
        var entries = await ReadAllAsync(archive, name => name.EndsWith(".json", StringComparison.Ordinal));

        // Assert
        entries.Should().Equal(
            (Entries[0].Name, Entries[0].Content),
            (Entries[1].Name, null),
            (Entries[2].Name, Entries[2].Content));
    }

    [Theory]
    [InlineData(CompressionLevel.NoCompression)]
    [InlineData(CompressionLevel.Optimal)]
    public async Task Size_SizesOnlyAfterTheData_IsKnownOnceTheEntryIsPassed(CompressionLevel level)
    {
        // Arrange
        var reader = new ZipStreamReader(ZipArchives.Upload(ZipArchives.BuildUnseekable(level, Entries)));
        var cancellationToken = TestContext.Current.CancellationToken;
        await reader.ReadNextEntryAsync(cancellationToken);
        var photo = await reader.ReadNextEntryAsync(cancellationToken);
        var sizeBefore = photo!.Size;

        // Act
        await reader.ReadNextEntryAsync(cancellationToken);

        // Assert
        sizeBefore.Should().BeNull();
        photo.Size.Should().Be(Entries[1].Content.Length);
    }

    [Fact]
    public async Task ReadNextEntryAsync_EmptyEntryWithSizesAfterTheData_ReadsNothingFromIt()
    {
        // Act
        var entries = await ReadAllAsync(ZipArchives.BuildWithDescriptor("empty.json", []), _ => true);

        // Assert
        entries.Should().Equal(("empty.json", string.Empty));
    }

    [Fact]
    public async Task ReadNextEntryAsync_DescriptorWithEightByteSizes_ReadsTheEntry()
    {
        // Arrange
        var archive = ZipArchives.BuildWithDescriptor("big.json", Encoding.UTF8.GetBytes(Entries[0].Content), hasZip64Sizes: true);

        // Act
        var entries = await ReadAllAsync(archive, _ => true);

        // Assert
        entries.Should().Equal(("big.json", Entries[0].Content));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadNextEntryAsync_EntryHoldingAnArchiveWithDescriptorsOfItsOwn_EndsAtItsOwnDescriptor(bool readsTheInnerArchive)
    {
        // Arrange
        var document = ZipArchives.BuildUnseekable(
            CompressionLevel.NoCompression, ("word/document.xml", new string('w', 3_000)), ("word/styles.xml", "<styles/>"));
        var archive = ZipArchives.BuildUnseekableFromBytes(
            CompressionLevel.NoCompression, ("files/report.docx", document), ("after.json", "{}"u8.ToArray()));

        // Act
        var entries = await ReadAllBytesAsync(archive, name => readsTheInnerArchive || name == "after.json");

        // Assert
        entries.Should().BeEquivalentTo(
            new (string, byte[]?)[] { ("files/report.docx", readsTheInnerArchive ? document : null), ("after.json", "{}"u8.ToArray()) },
            options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadNextEntryAsync_DataThatLooksLikeADescriptor_IsStillData(bool readsTheEntry)
    {
        // Arrange
        byte[] localHeader = [.. "PK\x03\x04"u8];
        List<byte> data = [.. ZipArchives.DataDescriptorSignatureBytes, .. "starts with the signature"u8];
        data.AddRange(DescriptorLookalike(data.Count, "none"u8));
        data.AddRange(DescriptorLookalike(data.Count + 1, localHeader));
        data.AddRange(new byte[200_000]);
        data.AddRange("PK\x07"u8);
        data.AddRange(DescriptorLookalike(data.Count - 1, localHeader));
        data.AddRange(ZipArchives.DataDescriptorSignatureBytes);
        var archive = ZipArchives.BuildUnseekableFromBytes(
            CompressionLevel.NoCompression, ("media/voice.ogg", [.. data]), ("after.json", "{}"u8.ToArray()));

        // Act
        var entries = await ReadAllBytesAsync(archive, name => readsTheEntry || name == "after.json");

        // Assert
        entries.Should().BeEquivalentTo(
            new (string, byte[]?)[] { ("media/voice.ogg", readsTheEntry ? [.. data] : null), ("after.json", "{}"u8.ToArray()) },
            options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadNextEntryAsync_EntriesWithSizesBeforeAndAfterTheData_ReadsThemAll(bool sizesAfterDataFirst)
    {
        // Arrange
        var withSizesAfter = ZipArchives.BuildUnseekable(CompressionLevel.Optimal, Entries[0], Entries[1]);
        var withSizesBefore = ZipArchives.Build(CompressionLevel.NoCompression, Entries[2]);
        var archive = sizesAfterDataFirst ? ZipArchives.Join(withSizesAfter, withSizesBefore) : ZipArchives.Join(withSizesBefore, withSizesAfter);

        // Act
        var entries = await ReadAllAsync(archive, _ => true);

        // Assert
        entries.Should().BeEquivalentTo(Entries.Select(entry => (entry.Name, (string?)entry.Content)));
    }

    [Fact]
    public async Task ReadNextEntryAsync_DescriptorWithoutItsSignature_RefusesTheArchiveAsRepacked()
    {
        // Arrange
        var archive = ZipArchives.BuildWithDescriptor("a.json", Encoding.UTF8.GetBytes(Entries[0].Content), hasSignature: false);

        // Act
        var rejection = await RejectionOfAsync(archive);

        // Assert
        rejection.Problem.Should().Be(ZipFormatProblem.SizeAfterData);
        rejection.Reason.Should().Be(FileImportRejection.Repacked);
        rejection.EntryName.Should().Be("a.json");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadNextEntryAsync_StoredDataNotMatchingItsChecksum_RefusesTheArchive(bool readsEntries)
    {
        // Arrange
        var archive = ZipArchives.BuildUnseekable(CompressionLevel.NoCompression, ("a.json", new string('a', 5_000)), Entries[0]);
        archive[30 + "a.json".Length + 100] ^= 1;

        // Act
        var rejection = await RejectionOfAsync(archive, readsEntries);

        // Assert
        rejection.Problem.Should().Be(ZipFormatProblem.Corrupt);
        rejection.Reason.Should().Be(FileImportRejection.Damaged);
        rejection.EntryName.Should().Be("a.json");
    }

    [Theory]
    [InlineData(CompressionLevel.NoCompression)]
    [InlineData(CompressionLevel.Optimal)]
    public async Task OpenRead_ContentNotMatchingTheChecksumInItsHeader_RefusesTheArchive(CompressionLevel level)
    {
        // Arrange
        var archive = ZipArchives.Build(level, ("a.json", new string('a', 5_000)), Entries[0]);
        archive[ZipArchives.CrcOffset] ^= 1;

        // Act
        var rejection = await RejectionOfAsync(archive);

        // Assert
        rejection.Problem.Should().Be(ZipFormatProblem.Corrupt);
        rejection.Reason.Should().Be(FileImportRejection.Damaged);
        rejection.EntryName.Should().Be("a.json");
    }

    [Fact]
    public async Task OpenRead_StoredDataChangedInAnEntryWithSizesInItsHeader_RefusesTheArchive()
    {
        // Arrange
        var archive = ZipArchives.Build(CompressionLevel.NoCompression, ("a.json", new string('a', 5_000)), Entries[0]);
        archive[30 + "a.json".Length + 100] ^= 1;

        // Act
        var rejection = await RejectionOfAsync(archive);

        // Assert
        rejection.Problem.Should().Be(ZipFormatProblem.Corrupt);
        rejection.EntryName.Should().Be("a.json");
    }

    [Fact]
    public async Task ReadNextEntryAsync_EntryWithSizesInItsHeaderSkippedUnread_IsNotChecked()
    {
        // Arrange
        var archive = ZipArchives.Build(CompressionLevel.NoCompression, ("a.json", new string('a', 5_000)), Entries[0]);
        archive[30 + "a.json".Length + 100] ^= 1;

        // Act
        var entries = await ReadAllAsync(archive, name => name != "a.json");

        // Assert
        entries.Select(entry => entry.Name).Should().Equal("a.json", Entries[0].Name);
        entries[1].Content.Should().Be(Entries[0].Content);
    }

    [Fact]
    public async Task OpenRead_InflatedContentNotMatchingItsChecksum_RefusesTheArchive()
    {
        // Arrange
        var archive = ZipArchives.BuildUnseekable(CompressionLevel.Optimal, ("a.json", new string('a', 5_000)));
        var checksumOffset = archive.AsSpan().LastIndexOf(ZipArchives.DataDescriptorSignatureBytes) + 4;
        archive[checksumOffset] ^= 1;

        // Act
        var rejection = await RejectionOfAsync(archive);

        // Assert
        rejection.Problem.Should().Be(ZipFormatProblem.Corrupt);
        rejection.EntryName.Should().Be("a.json");
    }

    [Theory]
    [InlineData(false, CompressionLevel.NoCompression, 20)]
    [InlineData(false, CompressionLevel.NoCompression, 200)]
    [InlineData(false, CompressionLevel.NoCompression, 40_000)]
    [InlineData(true, CompressionLevel.NoCompression, 20)]
    [InlineData(true, CompressionLevel.NoCompression, 200)]
    [InlineData(true, CompressionLevel.NoCompression, 40_000)]
    [InlineData(true, CompressionLevel.Optimal, 80)]
    public async Task ReadNextEntryAsync_ArchiveCutOff_RefusesItAsDamaged(bool sizesAfterData, CompressionLevel level, int keptBytes)
    {
        // Arrange
        var archive = Build(sizesAfterData, level, Entries)[..keptBytes];

        // Act
        var rejection = await RejectionOfAsync(archive);

        // Assert
        rejection.Problem.Should().Be(ZipFormatProblem.Truncated);
        rejection.Reason.Should().Be(FileImportRejection.Damaged);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public async Task ReadNextEntryAsync_ArchiveCutOffAtItsLastDescriptor_RefusesItAsDamaged(int bytesPastTheDescriptor)
    {
        // Arrange
        var whole = ZipArchives.BuildUnseekable(CompressionLevel.NoCompression, Entries);
        var archive = whole[..(ZipArchives.ListOfContentsOffset(whole) + bytesPastTheDescriptor)];

        // Act
        var rejection = await RejectionOfAsync(archive);

        // Assert
        rejection.Problem.Should().Be(ZipFormatProblem.Truncated);
        rejection.EntryName.Should().Be(Entries[2].Name);
    }

    [Fact]
    public async Task ReadNextEntryAsync_ArchiveCutOffBeforeItsListOfContents_RefusesItAsDamaged()
    {
        // Arrange
        var whole = ZipArchives.Build(CompressionLevel.NoCompression, Entries);
        var reader = new ZipStreamReader(ZipArchives.Upload(whole));
        var cancellationToken = TestContext.Current.CancellationToken;
        while (await reader.ReadNextEntryAsync(cancellationToken) is not null)
        {
        }

        var endOfEntries = (int)reader.BytesRead;

        // Act
        var rejection = await RejectionOfAsync(whole[..endOfEntries]);

        // Assert
        rejection.Problem.Should().Be(ZipFormatProblem.Truncated);
    }

    [Theory]
    [InlineData("""{ "messages": [] }""")]
    [InlineData("")]
    public async Task ReadNextEntryAsync_NotAZipArchive_RefusesItAsTheWrongType(string content)
    {
        // Act
        var rejection = await RejectionOfAsync(Encoding.UTF8.GetBytes(content));

        // Assert
        rejection.Problem.Should().Be(ZipFormatProblem.NotZip);
        rejection.Reason.Should().Be(FileImportRejection.WrongFileType);
    }

    [Fact]
    public async Task ReadNextEntryAsync_EncryptedEntry_RefusesTheArchive()
    {
        // Arrange
        var archive = ZipArchives.Build(CompressionLevel.NoCompression, Entries);
        archive[ZipArchives.FlagsOffset] |= 1;

        // Act
        var rejection = await RejectionOfAsync(archive);

        // Assert
        rejection.Problem.Should().Be(ZipFormatProblem.Encrypted);
        rejection.Reason.Should().Be(FileImportRejection.Repacked);
    }

    [Fact]
    public async Task ReadNextEntryAsync_UnsupportedCompression_RefusesTheArchive()
    {
        // Arrange
        const byte bzip2 = 12;
        var archive = ZipArchives.Build(CompressionLevel.NoCompression, Entries);
        archive[ZipArchives.MethodOffset] = bzip2;

        // Act
        var rejection = await RejectionOfAsync(archive);

        // Assert
        rejection.Problem.Should().Be(ZipFormatProblem.UnsupportedCompression);
        rejection.Reason.Should().Be(FileImportRejection.Repacked);
    }

    [Fact]
    public async Task OpenRead_DamagedCompressedData_RefusesTheArchive()
    {
        // Arrange
        var archive = ZipArchives.Build(CompressionLevel.Optimal, ("a.json", new string('a', 5_000)));
        var dataStart = 30 + "a.json".Length;
        archive[dataStart] = 0xFF;
        archive[dataStart + 1] = 0xFF;

        // Act
        var rejection = await RejectionOfAsync(archive);

        // Assert
        rejection.Problem.Should().Be(ZipFormatProblem.Corrupt);
        rejection.Reason.Should().Be(FileImportRejection.Damaged);
        rejection.EntryName.Should().Be("a.json");
    }
}
