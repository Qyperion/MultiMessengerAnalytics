using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport.Corpus;

public class ExportMessageNumbersTests
{
    [Theory]
    [InlineData("1700000002000000", 1700000002000000L)]
    [InlineData("42", 42L)]
    public void Of_AnIdOfDigits_IsItsNumber(string messageId, long number)
    {
        ExportMessageNumbers.Of(messageId).Should().Be(number);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("99999999999999999999")]
    public void Of_AnIdThatIsNoNumber_IsNull(string? messageId)
    {
        ExportMessageNumbers.Of(messageId).Should().BeNull();
    }
}
