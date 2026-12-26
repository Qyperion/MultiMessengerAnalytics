using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Navigation;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Navigation;

public class BrowserTitleTests
{
    [Theory]
    [InlineData("Pat", "Pat — MultiMessenger Analytics")]
    [InlineData(null, "MultiMessenger Analytics")]
    [InlineData("", "MultiMessenger Analytics")]
    public void Of_PutsThePageNameBeforeTheAppName(string? pageName, string expected)
    {
        // Act & Assert
        BrowserTitle.Of(pageName).Should().Be(expected);
    }

    [Theory]
    [InlineData("Pat", "Loading Pat… — MultiMessenger Analytics")]
    [InlineData(null, "Loading… — MultiMessenger Analytics")]
    public void Loading_NamesTheConversationOnceItIsKnown(string? conversationName, string expected)
    {
        // Act & Assert
        BrowserTitle.Loading(conversationName).Should().Be(expected);
    }
}
