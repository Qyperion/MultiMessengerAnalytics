using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Engagement;

public sealed class InfluenceStatisticsTests
{
    public static TheoryData<int> UserCounts => [5, 10, 20, 30, 50];

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void Influence_OnSyntheticGroup_ConservesReceivedReactionsAndReplies(int n)
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(n, includeMentions: true);
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        var influence = stats.Influence;
        var participantIds = users.Select(u => u.Id).ToHashSet();

        // Act
        int expectedReactions = messages
            .Where(m => !string.IsNullOrEmpty(m.FromId) && participantIds.Contains(m.FromId))
            .Sum(m => m.Reactions.Sum(r => r.Count));

        // Assert
        influence.UsersResults.Should().HaveCount(n);
        influence.UsersResults.Sum(r => r.ReceivedReactions).Should().Be(expectedReactions);
        influence.TotalReceivedReactions.Should().Be(expectedReactions);

        influence.UsersResults.Sum(r => r.ReceivedReplies).Should().Be(stats.InteractionNetwork.TotalReplyInteractions);
        influence.TotalReceivedReplies.Should().Be(stats.InteractionNetwork.TotalReplyInteractions);

        influence.UsersResults.Should().AllSatisfy(r => r.Reach.Should().BeInRange(0, n - 1));

        influence.UsersResults.Select(r => r.ReceivedEngagement).Should().BeInDescendingOrder();
    }

    [Fact]
    public void Influence_AggregatesReactionsReplies_AndReachAcrossReplyAndMention()
    {
        // Arrange
        var users = new List<User>
        {
            new() { Id = "a", FirstName = "A", Username = "alice" },
            new() { Id = "b", FirstName = "B", Username = "robert" },
            new() { Id = "c", FirstName = "C", Username = "carol" },
        };
        var date = new DateTime(2025, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var messages = new[]
        {
            TestMessages.Text("m1", "a", date, "hi", reactions: [React("👍", 2)]),
            TestMessages.Text("m2", "b", date.AddMinutes(1), "answer", replyTo: "m1"),  // b replies to a
            TestMessages.Text("m3", "c", date.AddMinutes(2), "@alice yo"),              // c mentions a
            TestMessages.Text("m4", "a", date.AddMinutes(3), "@robert hey"),            // a mentions b
            TestMessages.Text("m5", "a", date.AddMinutes(4), "more", reactions: [React("❤️", 1)]),
        };

        var network = AnalysisModules.InteractionNetwork(messages, users);
        var influence = new InfluenceStatistics(messages, users, network);

        // Act
        var a = influence.ResultByUserId["a"];

        // Assert
        a.ReceivedReactions.Should().Be(3);
        a.ReceivedReplies.Should().Be(1);
        a.Reach.Should().Be(2, "b replied and c mentioned a");
        a.ReceivedEngagement.Should().Be(4);

        a.TopReceivedReactions.Select(r => r.Emoji).Should().Equal("👍", "❤️");
        a.TopReceivedReactions.Select(r => r.Count).Should().Equal(2, 1);

        influence.ResultByUserId["b"].Reach.Should().Be(1, "only a reached in, via a mention");
        influence.ResultByUserId["c"].ReceivedEngagement.Should().Be(0);

        influence.TotalReceivedReactions.Should().Be(3);
        influence.TotalReceivedReplies.Should().Be(1);
        influence.UsersResults[0].UserId.Should().Be("a");
    }

    [Fact]
    public void PrivateDialog_InfluenceBuilds_WithoutThrowing_ForTwoUsers()
    {
        // Arrange
        var (messages, users) = CharacterizationDialog.Build();

        // Act
        var stats = Analyses.PrivateChat("p", "Private", messages, users);

        // Assert
        stats.Influence.UsersResults.Should().HaveCount(users.Count);
        stats.Influence.TotalReceivedReplies.Should().Be(stats.InteractionNetwork.TotalReplyInteractions);
    }

    [Fact]
    public void TopReceivedReactions_RankByCount_TieBreakByEmoji_AndKeepCustomEmoji()
    {
        // Arrange
        var users = new List<User>
        {
            new() { Id = "a", FirstName = "A" },
            new() { Id = "b", FirstName = "B" },
        };
        var date = new DateTime(2025, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var messages = new[]
        {
            // a draws 👍 ×3 (across two messages), a custom emoji ×2, and ❤️ / 😂 tied at one each.
            TestMessages.Text("m1", "a", date, "x", reactions: [React("👍", 2), React("❤️", 1)]),
            TestMessages.Text("m2", "a", date.AddMinutes(1), "y",
                reactions: [React("👍", 1), React("😂", 1), React("doc7", 2, custom: true)]),
            TestMessages.Text("m3", "b", date.AddMinutes(2), "z", reactions: [React("🔥", 5)]),
        };

        var network = AnalysisModules.InteractionNetwork(messages, users);
        var influence = new InfluenceStatistics(messages, users, network);

        // Act
        var a = influence.ResultByUserId["a"];
        // The equal-count tie breaks by emoji ordinal, where ❤️ precedes 😂.

        // Assert
        a.TopReceivedReactions.Select(r => r.Emoji).Should().Equal("👍", ReactionRanking.CustomEmojiKey, "❤️", "😂");
        a.TopReceivedReactions.Select(r => r.Count).Should().Equal(3, 2, 1, 1);
        a.TopReceivedReactions.Single(r => r.Emoji == ReactionRanking.CustomEmojiKey).IsCustomEmoji.Should().BeTrue();

        influence.ResultByUserId["b"].TopReceivedReactions.Should().ContainSingle().Which.Emoji.Should().Be("🔥");
    }

    [Fact]
    public void TopFans_RankInboundReactionSources_ByCount_AndConserveAgainstAttributed()
    {
        // Arrange
        var users = new List<User>
        {
            new() { Id = "a", FirstName = "A" },
            new() { Id = "b", FirstName = "B" },
            new() { Id = "c", FirstName = "C" },
        };
        var date = new DateTime(2025, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var messages = new[]
        {
            // b reacts to a twice (across two messages), c once; a reacts to b once.
            TestMessages.Text("m1", "a", date, "x", reactions: [ReactionWith("👍", 2, "b", "c")]),
            TestMessages.Text("m2", "a", date.AddMinutes(1), "y", reactions: [ReactionWith("❤️", 1, "b")]),
            TestMessages.Text("m3", "b", date.AddMinutes(2), "z", reactions: [ReactionWith("👍", 1, "a")]),
        };

        var network = AnalysisModules.InteractionNetwork(messages, users);
        var influence = new InfluenceStatistics(messages, users, network);

        // Act
        var a = influence.ResultByUserId["a"];

        // Assert
        a.TopFans.Select(fan => fan.UserId).Should().Equal("b", "c");
        a.TopFans.Select(fan => fan.Count).Should().Equal(2, 1);

        a.TopFans.Sum(fan => fan.Count).Should().BeLessThanOrEqualTo(network.AttributedReactions);
        influence.ResultByUserId["b"].TopFans.Should().ContainSingle().Which.UserId.Should().Be("a");
        influence.ResultByUserId["c"].TopFans.Should().BeEmpty("nobody reacted to c");
    }

    [Fact]
    public void TopFans_WithoutReactorData_AreEmptyForEveryMember()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(10);

        // Act
        var stats = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Assert
        stats.InteractionNetwork.AttributedReactions.Should().Be(0);
        stats.Influence.UsersResults.Should().OnlyContain(result => result.TopFans.Count == 0);
    }

    private static Reaction ReactionWith(string emoji, int count, params string[] reactorIds) =>
        new() { Emoji = emoji, Count = count, ReactorUserIds = reactorIds };
}
