using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global.SharedGroupPeopleTests;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class SharedGroupPeopleViewTests
{
    [Fact]
    public void APersonWithoutAName_IsNoNameWithTheirId_InTheTableAndTheGraph()
    {
        // Arrange — an account without a name keeps its id for one, in the group and on the chat list alike.
        var result = Summaries.Result(
            Nameless(Group("g1", ("7001", 5), ("7002", 4))),
            Nameless(Group("g2", ("7001", 3), ("7002", 2))));
        var privateChats = new Dictionary<string, string>(StringComparer.Ordinal) { ["7002"] = "7002" };

        // Act
        var view = new SharedGroupPeopleView(result, new GlobalChatNames(result), "me", privateChats);

        // Assert
        view.People.Select(person => person.Name).Should().Equal("No name · 7001", "No name · 7002");
        view.GraphNodes.Where(node => !node.IsGroup).Select(node => node.Name).Should().Equal("No name · 7001", "No name · 7002");
    }

    private static ChatSummary Nameless(ChatSummary group) =>
        group with { Authors = [.. group.Authors.Select(author => author with { Name = author.Id })] };

    [Fact]
    public void TheGraph_JoinsEachPersonToTheirGroups_GroupsFirst()
    {
        // Arrange — x wrote in three groups and has a private chat with me, y in two.
        var result = Summaries.Result(
            Group("g1", ("x", 5), ("y", 9)) with { Name = "One" },
            Group("g2", ("x", 3), ("y", 1)) with { Name = "Two" },
            Group("g3", ("x", 1)) with { Name = "Three" });
        var privateChats = new Dictionary<string, string>(StringComparer.Ordinal) { ["x"] = "Xavier" };

        // Act
        var view = new SharedGroupPeopleView(result, new GlobalChatNames(result), "me", privateChats);

        // Assert
        view.GraphNodes.Select(node => (node.Id, node.Name, node.IsGroup, node.LinksCount, node.DialogId)).Should().Equal(
            ("g:g1", "One", true, 2, "g1"),
            ("g:g2", "Two", true, 2, "g2"),
            ("g:g3", "Three", true, 1, "g3"),
            ("p:x", "Xavier", false, 3, "x"),
            ("p:y", "Y", false, 2, null));
        view.GraphLinks.Should().Equal(
            new SharedGraphLink("p:x", "g:g1"),
            new SharedGraphLink("p:x", "g:g2"),
            new SharedGraphLink("p:x", "g:g3"),
            new SharedGraphLink("p:y", "g:g1"),
            new SharedGraphLink("p:y", "g:g2"));
        view.GraphIsCut.Should().BeFalse();
    }
}
