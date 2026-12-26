using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class RosterNamesTests
{
    [Fact]
    public void Silent_IsTheRosterMembersWhoWroteNothing()
    {
        // Arrange
        User[] authors = [new() { Id = "a1", FirstName = "Ann" }];
        DtoUser[] roster = [new() { Id = "a1", FirstName = "Ann" }, new() { Id = "s1", FirstName = "Sam" }, new() { Id = "" }];

        // Act
        var silent = RosterNames.Silent(authors, roster);

        // Assert
        silent.Select(member => member.Id.Id).Should().Equal("s1");
    }

    [Fact]
    public void Build_ASilentMemberSharingAnAuthorsName_IsNumbered()
    {
        // Arrange
        User[] authors = [new() { Id = "a1", FirstName = "m" }];
        DtoUser[] roster = [new() { Id = "a1", FirstName = "m" }, new() { Id = "s1", FirstName = "m" }];

        // Act
        var names = RosterNames.Build(authors, roster);

        // Assert
        names["a1"].Should().Be("m");
        names["s1"].Should().Be("m 2");
    }

    [Fact]
    public void Build_TwoSilentMembersWithOneName_ReadMAndM2()
    {
        // Arrange
        DtoUser[] roster = [new() { Id = "s1", FirstName = "m" }, new() { Id = "s2", FirstName = "m" }];

        // Act
        var names = RosterNames.Build([], roster);

        // Assert
        names["s1"].Should().Be("m");
        names["s2"].Should().Be("m 2");
    }

    [Fact]
    public void Build_NumbersASilentMemberPastTheAnalysisOwnDuplicates()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(userCount: 3, includeServiceMessages: false);
        users[0] = users[0] with { FirstName = "m", LastName = string.Empty };
        users[1] = users[1] with { FirstName = "m", LastName = string.Empty };
        var analysis = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);
        DtoUser[] roster = [new() { Id = "silent", FirstName = "m" }];

        // Act
        var names = RosterNames.Build(analysis.Users, roster);

        // Assert
        analysis.Users.Select(user => user.FullName).Should().Contain(["m", "m 2"]);
        names["silent"].Should().Be("m 3");
    }

    [Theory]
    [InlineData("a1", "a2", "silent")]
    [InlineData("silent", "a2", "a1")]
    public void Build_NamesakesTheAnalysisNumbered_KeepTheirNumbers_InAnyRosterOrder(params string[] rosterOrder)
    {
        // Arrange
        User[] authors = [new() { Id = "a1", FirstName = "Alex" }, new() { Id = "a2", FirstName = "Alex", LastName = "2" }];
        var roster = rosterOrder.Select(id => new DtoUser { Id = id, FirstName = "Alex" });

        // Act
        var names = RosterNames.Build(authors, roster);

        // Assert
        names["a1"].Should().Be("Alex");
        names["a2"].Should().Be("Alex 2");
        names["silent"].Should().Be("Alex 3");
    }

    [Fact]
    public void Build_ANamelessSilentMember_IsItsId()
    {
        // Arrange
        DtoUser[] roster = [new() { Id = TestPeople.NamelessMemberId }];

        // Act
        var names = RosterNames.Build([], roster);

        // Assert
        names[TestPeople.NamelessMemberId].Should().Be(TestPeople.NamelessMemberId);
    }

    [Fact]
    public void Build_ASilentMemberNamedLikeANamelessOnesShownName_IsNumbered()
    {
        // Arrange
        DtoUser[] roster = [new() { Id = "s2", FirstName = "No name · 1001" }, new() { Id = "1001" }];

        // Act
        var names = RosterNames.Build([], roster);

        // Assert
        names["s2"].Should().Be("No name · 1001 2");
        MemberDisplayName.Of(names["1001"], "1001").Should().Be("No name · 1001");
    }

    [Fact]
    public void Build_ASilentMemberNamedLikeANamelessAuthorsShownName_IsNumbered()
    {
        // Arrange
        User[] authors = [new() { Id = "1001" }];
        DtoUser[] roster = [new() { Id = "s2", FirstName = "No name · 1001" }];

        // Act
        var names = RosterNames.Build(authors, roster);

        // Assert
        names["1001"].Should().Be("1001");
        names["s2"].Should().Be("No name · 1001 2");
    }

    [Fact]
    public void Build_AnAuthorTheRosterRenamed_TakesTheRosterName()
    {
        // Arrange
        User[] authors = [new() { Id = "a1", FirstName = "Old" }, new() { Id = "a2", FirstName = "New" }];
        DtoUser[] roster = [new() { Id = "a1", FirstName = "New" }];

        // Act
        var names = RosterNames.Build(authors, roster);

        // Assert
        names["a1"].Should().Be("New 2");
        names["a2"].Should().Be("New");
    }
}
