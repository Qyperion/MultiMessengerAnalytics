using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Highlights;

public sealed class GroupRecordsStatisticsTests
{
    private static readonly DateTime Origin = new(2025, 1, 6, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void FastestReplier_IsTheMemberWithTheLowestMedianLatency()
    {
        // Arrange
        var users = TestUsers.WithHandles("o", "f", "s");
        var messages = new List<Message>();
        int id = 1;
        var date = Origin;

        // Five anchors from o; f answers each after 1 minute (median 1), s answers each after 30 (median 30).
        for (int i = 0; i < 5; i++)
        {
            var anchor = $"a{id++}";
            messages.Add(Msg(anchor, "o", date));
            messages.Add(Msg($"m{id++}", "f", date.AddMinutes(1), replyTo: anchor));
            messages.Add(Msg($"m{id++}", "s", date.AddMinutes(30), replyTo: anchor));
            date = date.AddHours(3);
        }

        // Act
        var records = Build(messages, users);

        // Assert
        records.FastestReplier.Should().NotBeNull();
        records.FastestReplier.UserId.Should().Be("f");
        records.FastestReplier.ReplyCount.Should().Be(5);
        records.FastestReplier.MedianResponseTimeMinutes.Should().BeApproximately(1, 1e-6);
    }

    [Fact]
    public void FastestReplier_LeavesOutRepliesToOneself()
    {
        // Arrange
        var users = TestUsers.WithHandles("o", "f", "s");
        var messages = new List<Message>();

        // o goes on from their own message at once, f answers it after 2 minutes.
        for (int i = 0; i < 6; i++)
        {
            var date = Origin.AddHours(3 * i);
            messages.Add(Msg($"a{i}", "o", date));
            messages.Add(Msg($"own{i}", "o", date.AddSeconds(5), replyTo: $"a{i}"));
            messages.Add(Msg($"answer{i}", "f", date.AddMinutes(2), replyTo: $"a{i}"));
        }

        // Act
        var records = Build(messages, users);

        // Assert
        records.FastestReplier.Should().NotBeNull();
        records.FastestReplier.UserId.Should().Be("f");
        records.FastestReplier.MedianResponseTimeMinutes.Should().BeApproximately(2, 1e-6);
    }

    [Fact]
    public void FastestReplier_IsNull_BelowTheReplyFloor()
    {
        // Arrange
        var users = TestUsers.WithHandles("o", "f");
        var messages = new List<Message>();
        int id = 1;
        var date = Origin;

        // Only four replies from the sole replier — one short of the floor, so no record is awarded.

        // Act
        for (int i = 0; i < 4; i++)
        {
            var anchor = $"a{id++}";
            messages.Add(Msg(anchor, "o", date));
            messages.Add(Msg($"m{id++}", "f", date.AddMinutes(1), replyTo: anchor));
            date = date.AddHours(3);
        }

        // Assert
        Build(messages, users).FastestReplier.Should().BeNull();
    }

    [Fact]
    public void MostRepliedToMessage_CountsRepliesFromOtherAuthorsOnly()
    {
        // Arrange
        var users = TestUsers.WithHandles("a", "b", "c");
        var date = Origin;
        var messages = new List<Message>
        {
            Msg("hot", "a", date),                              // three inbound replies from others
            Msg("cold", "a", date.AddMinutes(1)),              // one inbound reply
            Msg("r1", "b", date.AddMinutes(2), replyTo: "hot"),
            Msg("r2", "c", date.AddMinutes(3), replyTo: "hot"),
            Msg("r3", "b", date.AddMinutes(4), replyTo: "hot"),
            Msg("self", "a", date.AddMinutes(5), replyTo: "hot"),  // author replying to own message — ignored
            Msg("r4", "c", date.AddMinutes(6), replyTo: "cold"),
        };

        // Act
        var record = Build(messages, users).MostRepliedToMessage;

        // Assert
        record.Should().NotBeNull();
        record.MessageId.Should().Be("hot");
        record.UserId.Should().Be("a");
        record.ReplyCount.Should().Be(3);
    }

    [Fact]
    public void MostRepliedToMessage_OfADuplicatedId_IsItsEarliestMessage()
    {
        // Arrange
        var users = TestUsers.WithHandles("a", "b", "c");
        var date = Origin;
        var messages = new List<Message>
        {
            Msg("m1", "a", date, text: "the original"),
            Msg("m1", "b", date.AddMinutes(1), text: "a late line with the same id"),
            Msg("r1", "c", date.AddMinutes(2), replyTo: "m1"),
            Msg("r2", "b", date.AddMinutes(3), replyTo: "m1"),
        };

        // Act
        var record = Build(messages, users).MostRepliedToMessage;

        // Assert
        record.Should().NotBeNull();
        record.UserId.Should().Be("a");
        record.Date.Should().Be(date);
        record.ReplyCount.Should().Be(2);
    }

    [Fact]
    public void LongestThread_ReportsChainLengthAndDistinctParticipants()
    {
        // Arrange
        var users = TestUsers.WithHandles("a", "b", "c");
        var date = Origin;
        var messages = new List<Message>
        {
            Msg("root", "a", date, text: "kick-off of the big thread"),
            Msg("r1", "b", date.AddMinutes(1), replyTo: "root"),
            Msg("r2", "c", date.AddMinutes(2), replyTo: "r1"),
            Msg("r3", "a", date.AddMinutes(3), replyTo: "r2"),
            Msg("short", "b", date.AddMinutes(4)),
            Msg("sr1", "c", date.AddMinutes(5), replyTo: "short"),
        };

        // Act
        var record = Build(messages, users).LongestThread;

        // Assert
        record.Should().NotBeNull();
        record.Length.Should().Be(4);
        record.DistinctParticipants.Should().Be(3);
        record.StarterMessageId.Should().Be("root");
        record.StarterUserId.Should().Be("a");
        record.StarterPreview.Should().Be("kick-off of the big thread");
    }

    [Fact]
    public void MostMentioned_IsTheMemberWithTheMostReceivedMentions()
    {
        // Arrange
        var users = new List<User>
        {
            new() { Id = "a", FirstName = "Alice", Username = "alice" },
            new() { Id = "b", FirstName = "Bobby", Username = "bobby" },
            new() { Id = "c", FirstName = "Carol", Username = "carol" },
        };
        var date = Origin;
        var messages = new List<Message>
        {
            Msg("m1", "a", date, text: "@bobby ping"),
            Msg("m2", "a", date.AddMinutes(1), text: "@bobby again"),
            Msg("m3", "c", date.AddMinutes(2), text: "@bobby yo"),
            Msg("m4", "b", date.AddMinutes(3), text: "@alice hey"),
        };

        // Act
        var record = Build(messages, users).MostMentioned;

        // Assert
        record.Should().NotBeNull();
        record.UserId.Should().Be("b");
        record.MentionsReceived.Should().Be(3);
    }

    [Fact]
    public void MostMentioned_IsNull_WithoutMentionEdges()
    {
        // Arrange & Act
        var users = TestUsers.WithHandles("a", "b");
        var date = Origin;
        var messages = new List<Message>
        {
            Msg("m1", "a", date),
            Msg("m2", "b", date.AddMinutes(1)),
        };

        // Assert
        Build(messages, users).MostMentioned.Should().BeNull();
    }

    [Fact]
    public void BiggestSession_RanksByDistinctSpeakersOverVolume()
    {
        // Arrange
        var users = TestUsers.WithHandles("a", "b", "c");
        var first = Origin;
        // Session one: three speakers, four messages. Session two (a day later): two speakers, six messages.
        var messages = new List<Message>
        {
            Msg("s1m1", "a", first),
            Msg("s1m2", "b", first.AddMinutes(1)),
            Msg("s1m3", "c", first.AddMinutes(2)),
            Msg("s1m4", "a", first.AddMinutes(3)),
        };
        var second = first.AddDays(1);
        for (int i = 0; i < 6; i++)
            messages.Add(Msg($"s2m{i}", i % 2 == 0 ? "a" : "b", second.AddMinutes(i)));

        // Act
        var record = Build(messages, users).BiggestSession;

        // Assert
        record.Should().NotBeNull();
        record.DistinctSpeakers.Should().Be(3);
        record.MessagesCount.Should().Be(4);
        record.Start.Should().Be(first);
    }

    [Fact]
    public void EarlyBirdAndNightOwl_SplitTheMembersByMeanTimeOfDay()
    {
        // Arrange
        var users = TestUsers.WithHandles("early", "late");
        var messages = new List<Message>();
        int id = 1;
        // Both clear the 30-message floor; "early" posts around 06:00, "late" around 22:00.
        for (int i = 0; i < 30; i++)
        {
            messages.Add(Msg($"e{id++}", "early", Origin.Date.AddDays(i).AddHours(6)));
            messages.Add(Msg($"l{id++}", "late", Origin.Date.AddDays(i).AddHours(22)));
        }

        // Act
        var records = Build(messages, users);

        // Assert
        records.EarlyBird.Should().NotBeNull();
        records.NightOwl.Should().NotBeNull();
        records.EarlyBird!.UserId.Should().Be("early");
        records.NightOwl.UserId.Should().Be("late");
        records.EarlyBird.MeanTimeOfDay.Hours.Should().Be(6);
        records.NightOwl.MeanTimeOfDay.Hours.Should().Be(22);
    }

    [Fact]
    public void NightOwl_MeanPastMidnight_IsMidnight_AndCountsAsLate()
    {
        // Arrange
        var users = TestUsers.WithHandles("wrap", "noon");
        var messages = new List<Message>();
        int id = 1;
        // "wrap" posts equally at 23:00 and 01:00 → 19 h and 21 h into the day, so midnight, not noon; "noon" anchors the pair.
        for (int i = 0; i < 15; i++)
        {
            messages.Add(Msg($"w{id++}", "wrap", Origin.Date.AddDays(i).AddHours(23)));
            messages.Add(Msg($"w{id++}", "wrap", Origin.Date.AddDays(i).AddHours(25)));
            messages.Add(Msg($"n{id++}", "noon", Origin.Date.AddDays(i).AddHours(12)));
            messages.Add(Msg($"n{id++}", "noon", Origin.Date.AddDays(i).AddHours(12)));
        }

        // Act
        var records = Build(messages, users);

        // Assert — counted from the 04:00 day start, midnight is the end of the day, and noon is no early bird.
        records.NightOwl!.UserId.Should().Be("wrap");
        records.NightOwl.MeanTimeOfDay.TotalMinutes.Should().BeApproximately(0, 1);
        records.EarlyBird.Should().BeNull();
    }

    [Fact]
    public void EarlyBird_TimesAroundTheDayStart_AverageToTheDaysMiddle_NotToItsStart()
    {
        // Arrange — "edge" posts equally at 03:00 and 05:00: the end of one day and the start of the next, so 16:00.
        var users = TestUsers.WithHandles("edge", "noon");
        var messages = new List<Message>();
        int id = 1;
        for (int i = 0; i < 15; i++)
        {
            messages.Add(Msg($"x{id++}", "edge", Origin.Date.AddDays(i).AddHours(3)));
            messages.Add(Msg($"x{id++}", "edge", Origin.Date.AddDays(i).AddHours(5)));
            messages.Add(Msg($"n{id++}", "noon", Origin.Date.AddDays(i).AddHours(12)));
            messages.Add(Msg($"n{id++}", "noon", Origin.Date.AddDays(i).AddHours(12)));
        }

        // Act
        var records = Build(messages, users);

        // Assert
        records.EarlyBird.Should().BeNull();
        records.NightOwl.Should().BeNull();
    }

    [Fact]
    public void EarlyBird_AverageJustPastMidnight_IsLateUnlessTheDayStartsAtMidnight()
    {
        // Arrange — "owl" averages 00:40, "lark" 08:00.
        var users = TestUsers.WithHandles("owl", "lark");
        var messages = new List<Message>();
        int id = 1;
        for (int i = 0; i < 30; i++)
        {
            messages.Add(Msg($"o{id++}", "owl", Origin.Date.AddDays(i).AddMinutes(40)));
            messages.Add(Msg($"l{id++}", "lark", Origin.Date.AddDays(i).AddHours(8)));
        }

        // Act
        var fromFour = Build(messages, users);
        var fromMidnight = Build(messages, users, DayBoundary.Midnight);

        // Assert
        fromFour.EarlyBird!.UserId.Should().Be("lark");
        fromFour.NightOwl!.UserId.Should().Be("owl");
        fromMidnight.EarlyBird!.UserId.Should().Be("owl");
        fromMidnight.NightOwl.Should().BeNull();
    }

    [Fact]
    public void TimeRecords_AreNull_WhenEveryAverageFallsInTheDaytime()
    {
        // Arrange — averages of 12:33 and 19:39: the earliest is no early bird, the latest no night owl.
        var users = TestUsers.WithHandles("noon", "evening");
        var messages = new List<Message>();
        int id = 1;
        for (int i = 0; i < 30; i++)
        {
            messages.Add(Msg($"n{id++}", "noon", Origin.Date.AddDays(i).AddHours(12).AddMinutes(33)));
            messages.Add(Msg($"e{id++}", "evening", Origin.Date.AddDays(i).AddHours(19).AddMinutes(39)));
        }

        // Act
        var records = Build(messages, users);

        // Assert
        records.EarlyBird.Should().BeNull();
        records.NightOwl.Should().BeNull();
    }

    [Fact]
    public void TimeRecords_StopAtTheirCutOffs()
    {
        // Arrange — 09:59 is still early and 22:01 already late; 10:30 and 21:30 are neither.
        var users = TestUsers.WithHandles("a", "b", "c", "d");
        var messages = new List<Message>();
        int id = 1;
        for (int i = 0; i < 30; i++)
        {
            var day = Origin.Date.AddDays(i);
            messages.Add(Msg($"a{id++}", "a", day.AddHours(9).AddMinutes(59)));
            messages.Add(Msg($"b{id++}", "b", day.AddHours(22).AddMinutes(1)));
            messages.Add(Msg($"c{id++}", "c", day.AddHours(10).AddMinutes(30)));
            messages.Add(Msg($"d{id++}", "d", day.AddHours(21).AddMinutes(30)));
        }

        // Act
        var records = Build(messages, users);
        var withoutEdges = Build(messages.Where(message => message.FromId is "c" or "d").ToList(), users);

        // Assert
        records.EarlyBird!.UserId.Should().Be("a");
        records.NightOwl!.UserId.Should().Be("b");
        withoutEdges.EarlyBird.Should().BeNull();
        withoutEdges.NightOwl.Should().BeNull();
    }

    [Fact]
    public void TimeRecords_AreNull_WhenOnlyOneMemberClearsTheFloor()
    {
        // Arrange
        var users = TestUsers.WithHandles("solo", "quiet");
        var messages = new List<Message>();
        int id = 1;
        for (int i = 0; i < 30; i++)
            messages.Add(Msg($"s{id++}", "solo", Origin.Date.AddDays(i).AddHours(8)));
        messages.Add(Msg($"q{id++}", "quiet", Origin.AddHours(3)));

        // Act
        var records = Build(messages, users);

        // Assert
        records.EarlyBird.Should().BeNull();
        records.NightOwl.Should().BeNull();
    }

    [Fact]
    public void SameInputTwice_ProducesIdenticalRecords()
    {
        // Arrange & Act
        var first = Analyses.Group(14, mentions: true).GroupRecords;
        var second = Analyses.Group(14, mentions: true).GroupRecords;

        // Assert
        first.FastestReplier.Should().Be(second.FastestReplier);
        first.MostRepliedToMessage.Should().Be(second.MostRepliedToMessage);
        first.LongestThread.Should().Be(second.LongestThread);
        first.MostMentioned.Should().Be(second.MostMentioned);
        first.BiggestSession.Should().Be(second.BiggestSession);
        first.EarlyBird.Should().Be(second.EarlyBird);
        first.NightOwl.Should().Be(second.NightOwl);
    }

    [Fact]
    public void DegenerateGroup_YieldsAllNullRecords_WithoutThrowing()
    {
        // Arrange
        var start = new DateTime(2023, 1, 9, 8, 0, 0, DateTimeKind.Utc);
        var messages = new List<Message>
        {
            TestMessages.Service("s1", start),
            TestMessages.Service("s2", start.AddMinutes(5)),
        };
        var stats = new DialogAnalysisResult("d", "Degenerate", messages, [], new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var records = stats.GroupRecords;

        // Assert
        records.FastestReplier.Should().BeNull();
        records.MostRepliedToMessage.Should().BeNull();
        records.LongestThread.Should().BeNull();
        records.MostMentioned.Should().BeNull();
        records.BiggestSession.Should().BeNull();
        records.EarlyBird.Should().BeNull();
        records.NightOwl.Should().BeNull();
    }

    private static GroupRecordsStatistics Build(
        IReadOnlyList<Message> messages, IReadOnlyList<User> users, DayBoundary? dayBoundary = null)
    {
        var ordered = messages.OrderBy(message => message.Date).ToList();
        var sessions = new DialogSessionStatistics(ordered, new StatisticsConfiguration());
        var network = AnalysisModules.InteractionNetwork(messages, users);
        return AnalysisModules.GroupRecords(messages, users, sessions, network, dayBoundary ?? DayBoundary.Default);
    }

    private static Message Msg(string id, string from, DateTime date, string? replyTo = null, string text = "a short ordinary sentence") =>
        TestMessages.Text(id, from, date, text, replyTo);
}
