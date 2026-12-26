using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport.Json;

public class JsonLinesReaderTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    private static byte[] WithByteOrderMark(string text) => [0xEF, 0xBB, 0xBF, .. Utf8(text)];

    private static JsonLinesReader ReaderOf(byte[] bytes, int bytesPerRead = 4096, int maxLineBytes = JsonLinesReader.DefaultMaxLineBytes) =>
        new(new TricklingStream(bytes, bytesPerRead), maxLineBytes);

    private static async Task<string?> NextAsync(JsonLinesReader reader)
    {
        using var document = await reader.ReadAsync(Cancellation);
        return document?.RootElement.GetRawText();
    }

    private static async Task<List<(string Line, int Number)>> ReadAllAsync(JsonLinesReader reader)
    {
        List<(string, int)> lines = [];
        while (await NextAsync(reader) is { } line)
            lines.Add((line, reader.LineNumber));

        return lines;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4096)]
    public async Task ReadAsync_GivesEachLineInTurn_PassingOverTheByteOrderMarkAndBlankLines(int bytesPerRead)
    {
        // Arrange — the last line has no line end.
        var bytes = WithByteOrderMark("{\"a\":1}\r\n\r\n \t\n{\"b\":[1,2]}\n{\"c\":\"ї\"}");
        using var reader = ReaderOf(bytes, bytesPerRead);

        // Act
        var lines = await ReadAllAsync(reader);

        // Assert
        lines.Should().Equal(("{\"a\":1}", 1), ("{\"b\":[1,2]}", 4), ("{\"c\":\"ї\"}", 5));
        reader.BytesRead.Should().Be(bytes.Length);
        (await reader.ReadAsync(Cancellation)).Should().BeNull();
    }

    [Fact]
    public async Task BytesRead_CountsTheStreamUpToTheEndOfTheLineRead()
    {
        // Arrange
        using var reader = ReaderOf(WithByteOrderMark("{\"a\":1}\r\n{\"b\":2}\n"));

        // Act
        await NextAsync(reader);

        // Assert
        reader.BytesRead.Should().Be(3 + 9);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\uFEFF")]
    [InlineData("\n\r\n  \n")]
    public async Task ReadAsync_StreamWithNoLine_EndsAtOnce(string text)
    {
        // Arrange
        using var reader = ReaderOf(Utf8(text), bytesPerRead: 1);

        // Act
        var lines = await ReadAllAsync(reader);

        // Assert
        lines.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadAsync_ALineThatIsNotJson_IsReportedWithItsNumber_AndTheNextLineReadsOn()
    {
        // Arrange
        using var reader = ReaderOf(Utf8("{\"a\":1}\n{\"b\":\n{\"c\":3} {\"d\":4}\n{\"e\":5}\n"));
        await NextAsync(reader);

        // Act
        var broken = await FluentActions.Awaiting(() => NextAsync(reader)).Should().ThrowAsync<JsonLinesException>();
        var twoValues = await FluentActions.Awaiting(() => NextAsync(reader)).Should().ThrowAsync<JsonLinesException>();

        // Assert
        broken.Which.Should().BeEquivalentTo(new { Problem = JsonLinesProblem.NotJson, LineNumber = 2 });
        twoValues.Which.LineNumber.Should().Be(3);
        (await NextAsync(reader)).Should().Be("{\"e\":5}");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4096)]
    public async Task ReadAsync_LastLineBrokenOff_IsReportedAsSuch_AndTheStreamEnds(int bytesPerRead)
    {
        // Arrange
        using var reader = ReaderOf(Utf8("{\"a\":1}\n{\"b\":[1,"), bytesPerRead);
        await NextAsync(reader);

        // Act
        var act = () => NextAsync(reader);

        // Assert
        (await act.Should().ThrowAsync<JsonLinesException>()).Which.Should().BeEquivalentTo(new { Problem = JsonLinesProblem.BrokenOff, LineNumber = 2 });
        (await NextAsync(reader)).Should().BeNull();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(4096)]
    public async Task ReadAsync_ALineLongerThanTheReaderHolds_IsReportedWithItsNumber_AndTheNextLineReadsOn(int bytesPerRead)
    {
        // Arrange
        var longLine = "{\"text\":\"" + new string('x', 100) + "\"}";
        using var reader = ReaderOf(Utf8("{\"a\":1}\n" + longLine + "\r\n{\"b\":2}\n"), bytesPerRead, maxLineBytes: 16);
        await NextAsync(reader);

        // Act
        var act = () => NextAsync(reader);

        // Assert
        (await act.Should().ThrowAsync<JsonLinesException>()).Which.Should().BeEquivalentTo(new { Problem = JsonLinesProblem.TooLong, LineNumber = 2 });
        (await NextAsync(reader)).Should().Be("{\"b\":2}");
        reader.LineNumber.Should().Be(3);
    }

    [Fact]
    public async Task ReadAsync_ALongLastLine_IsReported_AndTheStreamEnds()
    {
        // Arrange
        using var reader = ReaderOf(Utf8("{\"a\":1}\n{\"text\":\"" + new string('x', 100) + "\"}"), bytesPerRead: 7, maxLineBytes: 16);
        await NextAsync(reader);

        // Act
        var act = () => NextAsync(reader);

        // Assert
        (await act.Should().ThrowAsync<JsonLinesException>()).Which.Problem.Should().Be(JsonLinesProblem.TooLong);
        (await NextAsync(reader)).Should().BeNull();
    }

    [Fact]
    public async Task ReadAsync_LinesFarLargerThanItsFirstBuffer_ReadWhole()
    {
        // Arrange
        var longText = new string('y', 300_000);
        var text = new StringBuilder();
        for (var number = 0; number < 5_000; number++)
            text.Append("{\"n\":").Append(number).Append("}\n");
        text.Append("{\"long\":\"").Append(longText).Append("\"}\n{\"n\":5000}\n");
        using var reader = ReaderOf(Utf8(text.ToString()), bytesPerRead: 8192);

        // Act
        var lines = await ReadAllAsync(reader);

        // Assert
        lines.Should().HaveCount(5_002);
        lines[5_000].Line.Should().HaveLength(longText.Length + 11);
        lines[^1].Should().Be(("{\"n\":5000}", 5_002));
    }
}
