using MultiMessengerAnalytics.E2ETests.Invariants;

using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.E2ETests;

public class BadTextPatternTests
{
    private static readonly Regex BadText = new(InPageScript.BadTextPattern, RegexOptions.None, TimeSpan.FromSeconds(1));

    [Theory]
    [InlineData("Average NaN")]
    [InlineData("undefined messages")]
    [InlineData("Infinity×")]
    [InlineData("a share of ∞%")]
    [InlineData("1.5e10 chars")]
    [InlineData("a share of -1e5")]
    [InlineData("{0} chats")]
    [InlineData("System.Int32")]
    [InlineData("MultiMessengerAnalytics.Domain.User")]
    public void FlagsAValueThatFailedToFormat(string text)
    {
        // Act
        var flagged = BadText.IsMatch(text);

        // Assert
        Assert.True(flagged);
    }

    [Theory]
    [InlineData("Jordan Quill · f8640b20-1947-4e67-8f08-24e76e2b4964")]
    [InlineData("4e67abcd-0000-4000-8000-000000000000")]
    [InlineData(@"C:\Temp\MultiMessengerAnalytics-E2E\b3a10b0c789b4ba9a3bd185856d33784")]
    [InlineData("1,234 messages in 2e")]
    [InlineData("4 to 0: ∞×")]
    [InlineData("session=…7e75")]
    public void LeavesAnIdOrAnOrdinaryNumberAlone(string text)
    {
        // Act
        var flagged = BadText.IsMatch(text);

        // Assert
        Assert.False(flagged);
    }
}
