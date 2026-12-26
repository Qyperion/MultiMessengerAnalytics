using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport.Text;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport.Text;

public class TextLineReaderTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    private static byte[] WithByteOrderMark(string text) => [0xEF, 0xBB, 0xBF, .. Utf8(text)];

    // Hands the bytes out the way an upload does: a few at a time, and only to an asynchronous read.
    private static TextLineReader ReaderOf(byte[] bytes, int bytesPerRead = 4096, int maxLineBytes = TextLineReader.DefaultMaxLineBytes) =>
        new(ZipArchives.Upload(bytes, bytesPerRead), maxLineBytes);

    private static async Task<List<TextLine>> ReadAllAsync(TextLineReader reader)
    {
        List<TextLine> lines = [];
        while (await reader.ReadAsync(Cancellation) is { } line)
            lines.Add(line);

        return lines;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4096)]
    public async Task ReadAsync_GivesEveryLineWithHowItEnded_PassingOverTheByteOrderMark(int bytesPerRead)
    {
        // Arrange
        var bytes = WithByteOrderMark("first\r\n\nthird\nline\rwith a bare return\r\nlast");
        using var reader = ReaderOf(bytes, bytesPerRead);

        // Act
        var lines = await ReadAllAsync(reader);

        // Assert
        lines.Should().Equal(
            new TextLine("first", TextLineEnd.CarriageReturnLineFeed, IsCut: false),
            new TextLine("", TextLineEnd.LineFeed, IsCut: false),
            new TextLine("third", TextLineEnd.LineFeed, IsCut: false),
            new TextLine("line\rwith a bare return", TextLineEnd.CarriageReturnLineFeed, IsCut: false),
            new TextLine("last", TextLineEnd.EndOfStream, IsCut: false));
        reader.LineNumber.Should().Be(5);
        reader.BytesRead.Should().Be(bytes.Length);
        (await reader.ReadAsync(Cancellation)).Should().BeNull();
    }

    [Fact]
    public async Task ReadAsync_TextThatEndsWithALineEnd_HasNoEmptyLineAfterIt()
    {
        // Arrange
        using var reader = ReaderOf(Utf8("one\ntwo\r\n"));

        // Act
        var lines = await ReadAllAsync(reader);

        // Assert
        lines.Select(line => line.Text).Should().Equal("one", "two");
    }

    [Theory]
    [InlineData("")]
    [InlineData("\uFEFF")]
    public async Task ReadAsync_StreamWithNoText_EndsAtOnce(string text)
    {
        // Arrange
        using var reader = ReaderOf(Utf8(text), bytesPerRead: 1);

        // Act
        var line = await reader.ReadAsync(Cancellation);

        // Assert
        line.Should().BeNull();
        reader.LineNumber.Should().Be(0);
        reader.BytesRead.Should().Be(Utf8(text).Length);
    }

    [Fact]
    public async Task BytesRead_CountsTheStreamUpToTheEndOfTheLineRead()
    {
        // Arrange
        using var reader = ReaderOf(WithByteOrderMark("ї\r\nnext\n"));

        // Act
        await reader.ReadAsync(Cancellation);

        // Assert
        reader.BytesRead.Should().Be(3 + 2 + 2);
    }

    // Lines of every length the reader holds, each end at another offset of its buffer and of the reads.
    [Theory]
    [InlineData(16, 1)]
    [InlineData(30, 5)]
    [InlineData(62, 4096)]
    [InlineData(62, 7)]
    public async Task ReadAsync_LinesEndingAtEveryOffset_ReadWhole(int maxLineBytes, int bytesPerRead)
    {
        // Arrange
        var expected = Enumerable.Range(0, maxLineBytes + 1)
            .Select(length => new TextLine(
                new string((char)('a' + (length % 26)), length),
                length % 2 == 0 ? TextLineEnd.LineFeed : TextLineEnd.CarriageReturnLineFeed,
                IsCut: false))
            .ToList();
        var text = string.Concat(expected.Select(line => line.Text + (line.End == TextLineEnd.LineFeed ? "\n" : "\r\n")));
        using var reader = ReaderOf(Utf8(text), bytesPerRead, maxLineBytes);

        // Act
        var lines = await ReadAllAsync(reader);

        // Assert
        lines.Should().Equal(expected);
        reader.CutLines.Should().Be(0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4096)]
    public async Task ReadAsync_CharactersOfSeveralBytes_AcrossTheReads_ReadWhole(int bytesPerRead)
    {
        // Arrange
        var expected = Enumerable.Range(0, 12).Select(shift => new string('x', shift) + "ї🙂є").ToList();
        using var reader = ReaderOf(Utf8(string.Join('\n', expected)), bytesPerRead, maxLineBytes: 24);

        // Act
        var lines = await ReadAllAsync(reader);

        // Assert
        lines.Select(line => line.Text).Should().Equal(expected);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(4096)]
    public async Task ReadAsync_ALineLongerThanTheReaderHolds_KeepsItsStart_AndTheNextLineReadsOn(int bytesPerRead)
    {
        // Arrange — the cut falls inside "ї", which is left out whole.
        var bytes = Utf8("short\r\n" + "abcdefgїhijklmnopqrstuvwxyz\r\n" + "next\n");
        using var reader = ReaderOf(bytes, bytesPerRead, maxLineBytes: 8);

        // Act
        var lines = await ReadAllAsync(reader);

        // Assert
        lines.Should().Equal(
            new TextLine("short", TextLineEnd.CarriageReturnLineFeed, IsCut: false),
            new TextLine("abcdefg", TextLineEnd.CarriageReturnLineFeed, IsCut: true),
            new TextLine("next", TextLineEnd.LineFeed, IsCut: false));
        reader.CutLines.Should().Be(1);
        reader.LineNumber.Should().Be(3);
        reader.BytesRead.Should().Be(bytes.Length);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4096)]
    public async Task ReadAsync_ALineAsLongAsTheReaderHolds_EndingInACarriageReturnAndALineFeed_IsNotCut(int bytesPerRead)
    {
        // Arrange
        using var reader = ReaderOf(Utf8("12345678\r\nnext"), bytesPerRead, maxLineBytes: 8);

        // Act
        var lines = await ReadAllAsync(reader);

        // Assert
        lines.Should().Equal(
            new TextLine("12345678", TextLineEnd.CarriageReturnLineFeed, IsCut: false),
            new TextLine("next", TextLineEnd.EndOfStream, IsCut: false));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4096)]
    public async Task ReadAsync_ALongLastLine_KeepsItsStart_AndTheStreamEnds(int bytesPerRead)
    {
        // Arrange
        var bytes = Utf8("first\n" + new string('z', 100));
        using var reader = ReaderOf(bytes, bytesPerRead, maxLineBytes: 8);

        // Act
        var lines = await ReadAllAsync(reader);

        // Assert
        lines.Should().Equal(
            new TextLine("first", TextLineEnd.LineFeed, IsCut: false),
            new TextLine("zzzzzzzz", TextLineEnd.EndOfStream, IsCut: true));
        reader.BytesRead.Should().Be(bytes.Length);
    }

    [Fact]
    public async Task ReadAsync_ALineOfMegabytes_KeepsOnlyItsStart_AndTheNextLineReadsOn()
    {
        // Arrange
        var bytes = Utf8(new string('q', 4 * 1024 * 1024) + "\nafter\n");
        using var reader = ReaderOf(bytes, bytesPerRead: 64 * 1024, maxLineBytes: 64);

        // Act
        var lines = await ReadAllAsync(reader);

        // Assert
        lines.Select(line => (line.Text.Length, line.IsCut)).Should().Equal((64, true), (5, false));
        reader.BytesRead.Should().Be(bytes.Length);
    }

    [Fact]
    public async Task ReadAsync_BytesThatAreNotUtf8_ReadAsReplacementCharacters()
    {
        // Arrange — a byte that never starts a character, and a character broken off by the line end.
        byte[] bytes = [(byte)'a', 0xFF, (byte)'b', (byte)'\n', 0xE2, 0x82, (byte)'\n', .. Utf8("fine")];
        using var reader = ReaderOf(bytes, bytesPerRead: 2);

        // Act
        var lines = await ReadAllAsync(reader);

        // Assert
        lines.Select(line => line.Text).Should().Equal("a\uFFFDb", "\uFFFD", "fine");
    }
}
