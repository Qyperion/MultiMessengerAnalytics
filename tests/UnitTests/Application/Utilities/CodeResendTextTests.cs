using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class CodeResendTextTests
{
    [Theory]
    [InlineData(CodeChannel.Sms, "Send the code by SMS")]
    [InlineData(CodeChannel.Call, "Call me with the code")]
    [InlineData(CodeChannel.Fragment, "Send the code to Fragment")]
    [InlineData(CodeChannel.App, "Send the code to the Lumen app")]
    public void Label_NoWait_NamesTheWayTheCodeGoes(CodeChannel channel, string expected)
    {
        // Act & Assert
        CodeResendText.Label(channel, TimeSpan.Zero, "Lumen").Should().Be(expected);
    }

    [Theory]
    [InlineData(42.0, "Send the code by SMS (in 0:42)")]
    [InlineData(41.2, "Send the code by SMS (in 0:42)")]
    [InlineData(65.0, "Send the code by SMS (in 1:05)")]
    [InlineData(0.3, "Send the code by SMS (in 0:01)")]
    public void Label_WhileWaiting_CountsDownInWholeSeconds(double seconds, string expected)
    {
        // Act & Assert
        CodeResendText.Label(CodeChannel.Sms, TimeSpan.FromSeconds(seconds), "Lumen").Should().Be(expected);
    }
}
