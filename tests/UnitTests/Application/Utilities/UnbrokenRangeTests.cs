using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class UnbrokenRangeTests
{
    [Fact]
    public void Of_LeavesNoPlaceToBreakTheLine()
    {
        UnbrokenRange.Of("Mar 2021 – Jun 2022").Should().Be("Mar\u00A02021\u00A0–\u2060\u00A0Jun\u00A02022");
    }
}
