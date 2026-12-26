using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Network;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Network;

public sealed class InteractionNetworkStatisticsTests
{
    public static TheoryData<int> UserCounts => [5, 10, 20, 30, 50];

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void ReplyGraph_BuildsForNParticipants_AndConservesEdges(int n)
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(n);

        var network = AnalysisModules.InteractionNetwork(messages, users);

        // Act
        var participantIds = users.Select(u => u.Id).ToHashSet();

        // Assert
        network.ReplyEdges.Should().OnlyContain(edge =>
            edge.FromUserId != edge.ToUserId
            && participantIds.Contains(edge.FromUserId)
            && participantIds.Contains(edge.ToUserId)
            && edge.Count > 0);

        int edgeTotal = network.ReplyEdges.Sum(edge => edge.Count);
        network.TotalReplyInteractions.Should().Be(edgeTotal);
        network.RepliesSentByUserId.Values.Sum().Should().Be(edgeTotal);
        network.RepliesReceivedByUserId.Values.Sum().Should().Be(edgeTotal);

        network.RepliesSentByUserId.Should().HaveCount(n);
        network.RepliesReceivedByUserId.Should().HaveCount(n);
    }

    [Fact]
    public void ReplyGraph_ResolvesAuthors_AndExcludesSelfRepliesAndUnknownTargets()
    {
        // Arrange
        var users = MakeUsers(("a", null), ("b", null), ("c", null));
        var date = new DateTime(2025, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var messages = new[]
        {
            TestMessages.Text("m1", "a", date, "hi"),
            TestMessages.Text("m2", "b", date.AddMinutes(1), "answer", replyTo: "m1"),  // b -> a
            TestMessages.Text("m3", "a", date.AddMinutes(2), "back", replyTo: "m2"),    // a -> b
            TestMessages.Text("m4", "a", date.AddMinutes(3), "more", replyTo: "m3"),    // a -> a, self, excluded
            TestMessages.Text("m5", "b", date.AddMinutes(4), "ghost", replyTo: "zzz"),  // unknown target, excluded
            TestMessages.Text("m6", "c", date.AddMinutes(5), "me too", replyTo: "m1"),  // c -> a
        };

        // Act
        var network = AnalysisModules.InteractionNetwork(messages, users);

        // Assert
        network.TotalReplyInteractions.Should().Be(3);
        EdgeCount(network.ReplyEdges, "b", "a").Should().Be(1);
        EdgeCount(network.ReplyEdges, "a", "b").Should().Be(1);
        EdgeCount(network.ReplyEdges, "c", "a").Should().Be(1);
        network.ReplyEdges.Should().NotContain(edge => edge.FromUserId == edge.ToUserId);

        network.RepliesReceivedByUserId["a"].Should().Be(2);
        network.RepliesReceivedByUserId["b"].Should().Be(1);
        network.RepliesReceivedByUserId["c"].Should().Be(0);
    }

    [Fact]
    public void ReplyEdges_OfEqualCounts_PutThePairThatRepliedFirstFirst()
    {
        // Arrange
        var users = MakeUsers(("a", null), ("b", null), ("c", null));
        var date = new DateTime(2025, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var messages = new[]
        {
            TestMessages.Text("m1", "a", date, "hi"),
            TestMessages.Text("m2", "c", date.AddMinutes(1), "first", replyTo: "m1"),
            TestMessages.Text("m3", "b", date.AddMinutes(2), "second", replyTo: "m1"),
            TestMessages.Text("m4", "b", date.AddMinutes(3), "again", replyTo: "m1"),
            TestMessages.Text("m5", "c", date.AddMinutes(4), "again", replyTo: "m1"),
        };

        // Act
        var network = AnalysisModules.InteractionNetwork(messages, users);

        // Assert
        network.ReplyEdges.Select(edge => edge.FromUserId).Should().Equal("c", "b");
    }

    [Fact]
    public void MentionGraph_ResolvesHandles_CaseInsensitive_ExcludesSelf_AndCountsUnresolved()
    {
        // Arrange
        var users = MakeUsers(("a", "alice"), ("b", "robert"), ("c", "carol"));
        var date = new DateTime(2025, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var messages = new[]
        {
            TestMessages.Text("m1", "a", date, "hey @robert and @carol"),       // a -> b, a -> c
            TestMessages.Text("m2", "b", date.AddMinutes(1), "@alice thanks"),  // b -> a
            TestMessages.Text("m3", "a", date.AddMinutes(2), "@alice note"),    // self-mention, excluded
            TestMessages.Text("m4", "c", date.AddMinutes(3), "@nobody here"),   // unresolved
            TestMessages.Text("m5", "b", date.AddMinutes(4), "@Alice again"),   // b -> a, case-insensitive
        };

        // Act
        var network = AnalysisModules.InteractionNetwork(messages, users);

        // Assert
        network.TotalMentionInteractions.Should().Be(4);
        network.UnresolvedMentions.Should().Be(1);
        EdgeCount(network.MentionEdges, "a", "b").Should().Be(1);
        EdgeCount(network.MentionEdges, "a", "c").Should().Be(1);
        EdgeCount(network.MentionEdges, "b", "a").Should().Be(2);
        network.MentionEdges.Should().NotContain(edge => edge.FromUserId == edge.ToUserId);

        network.MentionsSentByUserId["a"].Should().Be(2);
        network.MentionsReceivedByUserId["a"].Should().Be(2);
        network.MentionsReceivedByUserId["c"].Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void MentionGraph_OnSyntheticGroup_ResolvesEveryHandle(int n)
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(n, includeMentions: true);

        // Act
        var network = AnalysisModules.InteractionNetwork(messages, users);

        // Assert
        network.TotalMentionInteractions.Should().BeGreaterThan(0);
        network.UnresolvedMentions.Should().Be(0, "every injected mention targets a real participant username");
        network.MentionsSentByUserId.Values.Sum().Should().Be(network.TotalMentionInteractions);
        network.MentionsReceivedByUserId.Values.Sum().Should().Be(network.TotalMentionInteractions);
        network.MentionEdges.Should().OnlyContain(edge => edge.FromUserId != edge.ToUserId);
    }

    [Fact]
    public void MentionGraph_UsesMentionNameUserId_ForHandlelessUser()
    {
        // Arrange
        var users = MakeUsers(("a", "alice"), ("b", "bob"), ("c", null));
        var date = new DateTime(2025, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var mentionName = new TextEntity { Type = TextEntityType.MentionName, Offset = 7, Length = 4, UserId = "c" };
        var messages = new[] { MsgEntities("m1", "a", date, "thanks Carl", mentionName) };

        // Act
        var network = AnalysisModules.InteractionNetwork(messages, users);

        // Assert
        network.TotalMentionInteractions.Should().Be(1);
        network.UnresolvedMentions.Should().Be(0);
        EdgeCount(network.MentionEdges, "a", "c").Should().Be(1);
        network.MentionsReceivedByUserId["c"].Should().Be(1);
    }

    [Fact]
    public void MentionGraph_LeavesOutAForward_WhoseMentionsAreItsAuthors()
    {
        // Arrange
        var users = MakeUsers(("a", "alice"), ("b", "robert"));
        var date = new DateTime(2025, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        Message[] messages =
        [
            TestMessages.Text("m1", "a", date, "@robert wins, read @news_channel"),
            MsgEntities("m2", "a", date.AddMinutes(1), "Robert wins",
                new TextEntity { Type = TextEntityType.MentionName, Offset = 0, Length = 6, UserId = "b" }),
        ];
        foreach (var message in messages)
            message.IsForwarded = true;

        // Act
        var network = AnalysisModules.InteractionNetwork(messages, users);

        // Assert
        network.TotalMentionInteractions.Should().Be(0);
        network.UnresolvedMentions.Should().Be(0);
        network.MentionsReceivedByUserId["b"].Should().Be(0);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public void MentionGraph_AHandleBesideFormattingAlone_IsReadFromTheText_OnlyWhereTheSourceDoesNotMarkEveryMention(bool entitiesAreComplete, int expected)
    {
        // Arrange
        var users = MakeUsers(("a", "alice"), ("b", "robert"));
        var message = new Message
        {
            MessageId = "1",
            FromId = "a",
            Date = new DateTime(2024, 1, 1, 9, 0, 0, DateTimeKind.Utc),
            Text = "come @robert now",
            Entities = [new TextEntity { Type = TextEntityType.Bold, Offset = 0, Length = 4 }],
        };

        // Act
        var network = AnalysisModules.InteractionNetwork([message], users, entitiesAreComplete);

        // Assert
        network.TotalMentionInteractions.Should().Be(expected);
    }

    [Fact]
    public void MentionGraph_EntityMention_ResolvesHandle_AndMentionNameOutsideGroupIsNotUnresolved()
    {
        // Arrange
        var users = MakeUsers(("a", "alice"), ("b", "bob"));
        var date = new DateTime(2025, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var handle = new TextEntity { Type = TextEntityType.Mention, Offset = 0, Length = 4 };       // "@bob"
        var outsider = new TextEntity { Type = TextEntityType.MentionName, Offset = 5, Length = 5, UserId = "x99" };
        var messages = new[] { MsgEntities("m1", "a", date, "@bob guest", handle, outsider) };

        // Act
        var network = AnalysisModules.InteractionNetwork(messages, users);

        // Assert
        network.TotalMentionInteractions.Should().Be(1);
        EdgeCount(network.MentionEdges, "a", "b").Should().Be(1);
        // Resolved by id but not a participant: dropped, and never counted as unresolved.
        network.UnresolvedMentions.Should().Be(0);
    }

    [Fact]
    public void MentionGraph_EntityMentionToUnknownHandle_CountsUnresolved()
    {
        // Arrange
        var users = MakeUsers(("a", "alice"), ("b", "bob"));
        var date = new DateTime(2025, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var ghost = new TextEntity { Type = TextEntityType.Mention, Offset = 0, Length = 6 };         // "@ghost"
        var messages = new[] { MsgEntities("m1", "a", date, "@ghost hi", ghost) };

        // Act
        var network = AnalysisModules.InteractionNetwork(messages, users);

        // Assert
        network.TotalMentionInteractions.Should().Be(0);
        network.UnresolvedMentions.Should().Be(1);
    }

    [Fact]
    public void MentionGraph_EntitiesAuthoritative_IgnoreRawAtHandlesWithoutMentionEntity()
    {
        // Arrange
        var users = MakeUsers(("a", "alice"), ("b", "bob"));
        var date = new DateTime(2025, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var code = new TextEntity { Type = TextEntityType.Code, Offset = 0, Length = 4 };
        var messages = new[] { MsgEntities("m1", "a", date, "@bob", code) };

        // Act
        var network = AnalysisModules.InteractionNetwork(messages, users);

        // Assert
        network.TotalMentionInteractions.Should().Be(0);
        network.UnresolvedMentions.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void ReactionGraph_WithoutReactorData_IsEmpty_AndEveryReactionIsUnattributed(int n)
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(n);
        var participantIds = users.Select(u => u.Id).ToHashSet();
        int totalReactions = messages
            .Where(m => !string.IsNullOrEmpty(m.FromId) && participantIds.Contains(m.FromId))
            .Sum(m => m.Reactions.Sum(r => r.Count));

        // Act
        var network = AnalysisModules.InteractionNetwork(messages, users);

        // Assert
        network.ReactionEdges.Should().BeEmpty();
        network.AttributedReactions.Should().Be(0);
        network.UnattributedReactions.Should().Be(totalReactions);
        network.ReactionsGivenByUserId.Values.Should().OnlyContain(v => v == 0);
        network.ReactionsReceivedAttributedByUserId.Values.Should().OnlyContain(v => v == 0);
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void ReactionGraph_WithReactorData_BuildsEdges_AndConservesCoverage(int n)
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(n, includeReactorIdentities: true);
        var participantIds = users.Select(u => u.Id).ToHashSet();
        int totalReactions = messages
            .Where(m => !string.IsNullOrEmpty(m.FromId) && participantIds.Contains(m.FromId))
            .Sum(m => m.Reactions.Sum(r => r.Count));

        // Act
        var network = AnalysisModules.InteractionNetwork(messages, users);

        // Assert
        network.ReactionEdges.Should().OnlyContain(edge =>
            edge.FromUserId != edge.ToUserId
            && participantIds.Contains(edge.FromUserId)
            && participantIds.Contains(edge.ToUserId)
            && edge.Count > 0);

        int edgeTotal = network.ReactionEdges.Sum(edge => edge.Count);
        network.AttributedReactions.Should().Be(edgeTotal);
        network.ReactionsGivenByUserId.Values.Sum().Should().Be(edgeTotal);
        network.ReactionsReceivedAttributedByUserId.Values.Sum().Should().Be(edgeTotal);
        network.ReactionsGivenByUserId.Should().HaveCount(n);
        network.ReactionsReceivedAttributedByUserId.Should().HaveCount(n);

        network.AttributedReactions.Should().BeGreaterThan(0);
        network.UnattributedReactions.Should().BeGreaterThan(0, "the fixture leaves some reactors undisclosed");
        (network.AttributedReactions + network.UnattributedReactions).Should().Be(totalReactions);
    }

    [Fact]
    public void ReactionGraph_ResolvesReactors_ExcludesSelfAndUnknown_AndReportsCoverage()
    {
        // Arrange
        var users = MakeUsers(("a", null), ("b", null), ("c", null));
        var date = new DateTime(2025, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var messages = new[]
        {
            // a's message: b and c reacted with 👍 (count 3, one reactor undisclosed), plus a self-reaction on 😀.
            Reacted("m1", "a", date, [React("👍", 3, "b", "c"), React("😀", 1, "a")]),
            // b's message: a reacted with ❤️ (count 2), and an unknown "zzz" that must be dropped.
            Reacted("m2", "b", date.AddMinutes(1), [React("❤️", 2, "a", "zzz")]),
            // c's message: all reactors hidden (no ids) — counts toward the total, attributes to nobody.
            Reacted("m3", "c", date.AddMinutes(2), [React("🔥", 4)]),
        };

        // Act
        var network = AnalysisModules.InteractionNetwork(messages, users);

        // Assert
        network.AttributedReactions.Should().Be(3);
        EdgeCount(network.ReactionEdges, "b", "a").Should().Be(1);
        EdgeCount(network.ReactionEdges, "c", "a").Should().Be(1);
        EdgeCount(network.ReactionEdges, "a", "b").Should().Be(1);
        network.ReactionEdges.Should().NotContain(edge => edge.FromUserId == edge.ToUserId);

        network.ReactionsReceivedAttributedByUserId["a"].Should().Be(2);
        network.ReactionsReceivedAttributedByUserId["b"].Should().Be(1);
        network.ReactionsReceivedAttributedByUserId["c"].Should().Be(0);
        network.ReactionsGivenByUserId["a"].Should().Be(1);
        network.ReactionsGivenByUserId["b"].Should().Be(1);
        network.ReactionsGivenByUserId["c"].Should().Be(1);

        // Total reactions on attributable messages = 3 + 1 + 2 + 4 = 10; attributed = 3, so 7 are unattributed.
        network.UnattributedReactions.Should().Be(7);
    }

    [Fact]
    public void ReactionPairs_FoldBothDirectionsOfEachPair()
    {
        // Arrange — b and c react to a; a reacts back to b.
        var users = MakeUsers(("a", null), ("b", null), ("c", null));
        var date = new DateTime(2025, 1, 1, 9, 0, 0, DateTimeKind.Utc);
        var messages = new[]
        {
            Reacted("m1", "a", date, [React("👍", 2, "b", "c")]),
            Reacted("m2", "b", date.AddMinutes(1), [React("❤️", 1, "a")]),
        };

        // Act
        var pairs = AnalysisModules.InteractionNetwork(messages, users).ReactionPairs;

        // Assert
        pairs.Should().Equal(
            new PairLink("a", "b", 1, 1, 2, 1.0),
            new PairLink("a", "c", 0, 1, 1, 0.0));
    }

    [Fact]
    public void PrivateDialog_NetworkBuilds_WithoutThrowing()
    {
        // Arrange
        var (messages, users) = CharacterizationDialog.Build();

        // Act
        var act = () => AnalysisModules.InteractionNetwork(messages, users);

        // Assert
        act.Should().NotThrow();
    }

    private static int EdgeCount(IReadOnlyList<InteractionEdge> edges, string from, string to) =>
        edges.Where(e => e.FromUserId == from && e.ToUserId == to).Sum(e => e.Count);

    private static List<User> MakeUsers(params (string Id, string? Username)[] users) =>
        users.Select(u => new User { Id = u.Id, FirstName = u.Id.ToUpperInvariant(), Username = u.Username }).ToList();

    private static Message MsgEntities(string id, string from, DateTime date, string text, params TextEntity[] entities) => new()
    {
        MessageId = id,
        FromId = from,
        Date = date,
        Text = text,
        Entities = [.. entities],
    };

    private static Message Reacted(string id, string from, DateTime date, List<Reaction> reactions) => new()
    {
        MessageId = id,
        FromId = from,
        Date = date,
        Text = string.Empty,
        Reactions = reactions,
    };

    private static Reaction React(string emoji, int count, params string[] reactorIds) =>
        new() { Emoji = emoji, Count = count, ReactorUserIds = reactorIds };
}
