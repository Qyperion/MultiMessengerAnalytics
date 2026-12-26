using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.MetaExport.Mapping;

public class MetaPlaceholderLinesTests
{
    [Theory]
    [InlineData("You sent an attachment.", "You sent an attachment")]
    [InlineData("Ви надіслали вкладення", "Ви надіслали вкладення")]
    [InlineData("Wait...", "Wait..")]
    public void LineOf_DropsOneFullStopAtTheEnd(string content, string line)
    {
        MetaPlaceholderLines.LineOf(content).Should().Be(line);
    }
}
