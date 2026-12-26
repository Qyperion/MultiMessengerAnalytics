using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public class MembershipEventTextTests
{
    [Theory]
    [InlineData(MembershipEventType.Joined, new string[0], "Dan joined")]
    [InlineData(MembershipEventType.Joined, new[] { "d" }, "Dan joined")]
    [InlineData(MembershipEventType.Joined, new[] { "c" }, "Carol joined — added by Dan")]
    [InlineData(MembershipEventType.Left, new string[0], "Dan left")]
    [InlineData(MembershipEventType.Left, new[] { "d" }, "Dan left")]
    [InlineData(MembershipEventType.Left, new[] { "c" }, "Carol removed by Dan")]
    public void Describe_NamesWhoActed_OnlyBesideSomeoneElse(MembershipEventType type, string[] affected, string expected)
    {
        // Arrange
        var action = new MessageServiceAction { Type = type, AffectedUserIds = affected, ActorUserId = "d" };
        var names = new Dictionary<string, string> { ["c"] = "Carol", ["d"] = "Dan" };

        // Act & Assert
        MembershipEventText.Describe(action, names).Should().Be(expected);
    }
}
