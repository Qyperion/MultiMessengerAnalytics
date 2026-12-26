using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport;

public class PooledReadBufferTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task FillAsync_PassesOverAByteOrderMark_AndCountsIt()
    {
        using var buffer = new PooledReadBuffer(new TricklingStream([0xEF, 0xBB, 0xBF, (byte)'a', (byte)'b'], bytesPerRead: 2));

        (await buffer.FillAsync(Cancellation)).Should().Be(0);
        buffer.IsStartChecked.Should().BeFalse();

        (await buffer.FillAsync(Cancellation)).Should().Be(3);
        buffer.IsStartChecked.Should().BeTrue();
        buffer.Unread.ToArray().Should().Equal((byte)'a');
    }

    [Fact]
    public async Task FillAsync_OfAShortStreamWithoutAByteOrderMark_ChecksItsStartAtItsEnd()
    {
        using var buffer = new PooledReadBuffer(new TricklingStream([(byte)'a'], bytesPerRead: 4));

        await buffer.FillAsync(Cancellation);
        buffer.IsStartChecked.Should().BeFalse();

        (await buffer.FillAsync(Cancellation)).Should().Be(0);
        buffer.IsEnded.Should().BeTrue();
        buffer.IsStartChecked.Should().BeTrue();
        buffer.Unread.ToArray().Should().Equal((byte)'a');
    }

    [Fact]
    public async Task FillAsync_KeepsWhatIsUnread_AndGrowsOnlyWhenItFillsTheArray()
    {
        var data = Enumerable.Range(0, 40).Select(value => (byte)value).ToArray();
        using var buffer = new PooledReadBuffer(new TricklingStream(data, bytesPerRead: 64), initialSize: 16);

        while (!buffer.IsEnded)
            await buffer.FillAsync(Cancellation);

        buffer.Unread.ToArray().Should().Equal(data);

        buffer.Take(30);
        buffer.Drop(4);
        buffer.UnreadMemory.ToArray().Should().Equal(data[30..36]);
    }
}
