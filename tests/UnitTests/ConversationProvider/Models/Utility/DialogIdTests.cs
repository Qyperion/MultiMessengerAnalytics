using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Models.Utility;

public class DialogIdTests
{
    [Fact]
    public void ComparisonOperators_FollowOrdinalOrderingAndHandleNull()
    {
        DialogId first = "A";
        DialogId second = "a";
        DialogId sameAsSecond = "a";
        DialogId? missing = null;

        (first < second).Should().BeTrue();
        (second > first).Should().BeTrue();
        (second <= sameAsSecond).Should().BeTrue();
        (second >= sameAsSecond).Should().BeTrue();
        (missing < first).Should().BeTrue();
        (first > missing).Should().BeTrue();
        (missing <= null).Should().BeTrue();
        (missing >= null).Should().BeTrue();
    }
}
