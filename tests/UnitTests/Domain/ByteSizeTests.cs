using AwesomeAssertions;

using MultiMessengerAnalytics.Domain;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain;

public sealed class ByteSizeTests : IDisposable
{
    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    [Theory]
    [InlineData(0L, "0 B")]
    [InlineData(512L, "512 B")]
    [InlineData(1_024L, "1.0 KB")]
    [InlineData(1_536L, "1.5 KB")]
    [InlineData(5L * 1024 * 1024 * 1024, "5.0 GB")]
    [InlineData(4_187_593_113L, "3.9 GB")]
    [InlineData(-2L * 1024 * 1024, "-2.0 MB")]
    public void ToString_KeepsOneDecimalFromKilobytesUp(long bytes, string expected)
    {
        new ByteSize(bytes).ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData(1_023L, "1023 B")]
    [InlineData(1_048_524L, "1023.9 KB")]
    [InlineData(1_048_525L, "1.0 MB")]
    [InlineData(1_048_575L, "1.0 MB")]
    [InlineData(-1_048_575L, "-1.0 MB")]
    [InlineData(1_073_741_823L, "1.0 GB")]
    [InlineData(long.MaxValue, "8.0 EB")]
    [InlineData(long.MinValue, "-8.0 EB")]
    public void ToString_ASizeThatRoundsUpToTheNextUnit_IsWrittenInIt(long bytes, string expected)
    {
        new ByteSize(bytes).ToString().Should().Be(expected);
    }

    [Fact]
    public void ToString_FollowsCurrentCulture()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("uk-UA");

        new ByteSize(5L * 1024 * 1024 * 1024).ToString().Should().Be("5,0 GB");
    }
}
