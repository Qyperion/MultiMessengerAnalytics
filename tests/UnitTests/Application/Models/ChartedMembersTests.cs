using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class ChartedMembersTests
{
    [Theory]
    [InlineData(10, 36, "the 10 most active members")]
    [InlineData(10, 11, "the 10 most active members")]
    [InlineData(10, 10, "all 10 members")]
    [InlineData(10, 4, "all 4 members")]
    [InlineData(10, 2, "both members")]
    [InlineData(10, 1, "the only member")]
    public void Words_PromiseNoMoreMembersThanTheGroupHas(int topK, int total, string inSentence)
    {
        // Act & Assert
        ChartedMembers.Of(topK, total).InSentence.Should().Be(inSentence);
    }
}
