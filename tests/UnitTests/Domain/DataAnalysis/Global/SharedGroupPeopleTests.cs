using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public class SharedGroupPeopleTests
{
    private const string OwnerId = "me";

    internal static ChatSummary Group(string id, params (string Id, int Messages)[] authors) =>
        Summaries.Chat(id, authors.Sum(author => author.Messages), DialogKind.Group) with
        {
            Authors = [.. authors.Select(author => new ChatSummaryAuthor { Id = author.Id, Name = author.Id.ToUpperInvariant(), MessagesCount = author.Messages })],
        };

    private static (string, int)[] People(string prefix, int count) =>
        [.. Enumerable.Range(1, count).Select(index => (prefix + index, 10))];

    [Fact]
    public void Pairs_PutTheMostSharedPeopleFirst_NotTheMostOverlapping()
    {
        // Arrange — "tiny1" and "tiny2" are the same three people; "big1" and "big2" share six out of twenty.
        var shared = People("s", 6);
        var groups = new[]
        {
            Group("tiny1", People("t", 3)),
            Group("tiny2", People("t", 3)),
            Group("big1", [.. shared, .. People("a", 7)]),
            Group("big2", [.. shared, .. People("b", 7)]),
        };

        // Act
        var people = new SharedGroupPeople(groups, OwnerId);

        // Assert
        people.Pairs.Select(pair => (pair.FirstGroupId, pair.SecondGroupId, pair.SharedPeople)).Should().Equal(
            ("big1", "big2", 6),
            ("tiny1", "tiny2", 3));
        people.Pairs[1].Jaccard.Should().Be(1);
    }

    [Fact]
    public void People_LeaveOutTheOwner()
    {
        // Arrange
        var groups = new[] { Group("g1", (OwnerId, 50), ("x", 5)), Group("g2", (OwnerId, 50), ("x", 1)) };

        // Act
        var people = new SharedGroupPeople(groups, OwnerId);

        // Assert
        people.People.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new SharedGroupPerson("x", "X", ["g1", "g2"], 6));
    }

    [Fact]
    public void ABotOfSeveralGroups_IsNoPersonTheyShare()
    {
        // Arrange — three people meet in both groups; the bot is the fourth author of each.
        static ChatSummary WithBot(ChatSummary group) => group with
        {
            Authors = [.. group.Authors, new ChatSummaryAuthor { Id = "bot", Name = "Poll bot", MessagesCount = 90, IsBot = true }],
        };
        var groups = new[] { WithBot(Group("g1", People("s", 3))), WithBot(Group("g2", People("s", 3))) };

        // Act
        var people = new SharedGroupPeople(groups, OwnerId);

        // Assert
        people.People.Select(person => person.Id).Should().BeEquivalentTo("s1", "s2", "s3");
        var pair = people.Pairs.Should().ContainSingle().Subject;
        pair.SharedPeople.Should().Be(3);
        pair.Jaccard.Should().Be(1);
    }
}
