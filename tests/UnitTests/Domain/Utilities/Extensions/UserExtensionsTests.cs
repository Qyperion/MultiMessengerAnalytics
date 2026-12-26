using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Domain.Utilities.Extensions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.Utilities.Extensions;

public class UserExtensionsTests
{
    private static readonly User[] Users =
    [
        new() { Id = "9001", FirstName = "Olena" },
        new() { Id = "" },
        new() { Id = "9002" },
        new() { Id = "9001", FirstName = "Olena" },
    ];

    [Fact]
    public void ToAttributableUserIds_KeepsNamelessIds_DropsEmptyOnes_InFirstSeenOrder()
    {
        Users.ToAttributableUserIds().Should().Equal("9001", "9002");
    }

    [Fact]
    public void ToAttributableUserIdSet_HoldsTheSameIds()
    {
        var ids = Users.ToAttributableUserIdSet();

        ids.Should().BeEquivalentTo(Users.ToAttributableUserIds());
        ids.Contains(string.Empty).Should().BeFalse();
    }

    [Fact]
    public void ToUserById_MapsEachIdToItsFirstUser()
    {
        var byId = Users.ToUserById();

        byId.Keys.Should().Equal("9001", "9002");
        byId["9001"].Should().BeSameAs(Users[0]);
    }
}
