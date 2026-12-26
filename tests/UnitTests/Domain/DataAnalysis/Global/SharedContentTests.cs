using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public class SharedContentTests
{
    [Theory]
    [InlineData("https://www.youtube.com/watch?v=x", "youtube.com/watch?v=x")]
    [InlineData("https://youtu.be/abc", "youtu.be/abc")]
    [InlineData("https://m.example.com/post/1", "m.example.com/post/1")]
    public void NormalizedLink_KeepsASitesMirrorsApart_AsTheStoredKeysDo(string url, string expected) =>
        SharedContent.NormalizedLink(url).Should().Be(expected);
}
