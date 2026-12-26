using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Global;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global.SharedGroupPeopleTests;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public class GroupsInCommonTests
{
    private const string OwnerId = "me";

    [Fact]
    public void With_ListsThePersonsGroups_WhereTheyWroteMostFirst()
    {
        // Arrange
        var groups = new[] { Group("g1", ("x", 5), ("y", 9)), Group("g2", ("x", 40)), Group("g3", ("y", 1)), Group("g4", ("x", 5)) };

        // Act
        var common = new GroupsInCommon(groups, OwnerId);

        // Assert
        common.With("x").Select(group => (group.Group.DialogId, group.TheirMessagesCount)).Should().Equal(("g2", 40), ("g1", 5), ("g4", 5));
        common.With("nobody").Should().BeEmpty();
    }

    [Fact]
    public void TheOwner_SharesNoGroup()
    {
        // Arrange
        var groups = new[] { Group("g1", (OwnerId, 5), ("x", 1)) };

        // Act
        var common = new GroupsInCommon(groups, OwnerId);

        // Assert
        common.With(OwnerId).Should().BeEmpty();
        common.IsEmpty.Should().BeFalse();
    }
}
