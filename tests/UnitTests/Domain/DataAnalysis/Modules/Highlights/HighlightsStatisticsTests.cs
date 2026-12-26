using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Highlights;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Highlights;

public class HighlightsStatisticsTests
{
    [Fact]
    public void Highlights_SurfaceStandoutMaxima()
    {
        // Arrange — day 1 (2 msgs), day 2 (4 msgs, a 3-message u1 monologue).
        var messages = new List<Message>
        {
            Message("u1", "a", new DateTime(2024, 1, 1, 9, 0, 0)),
            Message("u2", "b", new DateTime(2024, 1, 1, 9, 1, 0)),
            Message("u1", "c", new DateTime(2024, 1, 2, 9, 0, 0)),
            Message("u1", "d", new DateTime(2024, 1, 2, 9, 2, 0)),
            Message("u1", "e", new DateTime(2024, 1, 2, 9, 4, 0)),
            Message("u2", "f", new DateTime(2024, 1, 2, 9, 6, 0)),
        };
        var users = TestUsers.AliceAndBob();

        // Act
        var highlights = Build(messages, users);

        // Assert
        highlights.BiggestDay!.Date.Should().Be(new DateTime(2024, 1, 2));
        highlights.BiggestDay.MessagesCount.Should().Be(4);
        highlights.BiggestDay.FirstMessageId.Should().Be("c");

        highlights.BusiestHour!.Hour.Should().Be(9);
        highlights.BusiestHour.MessagesCount.Should().Be(6);

        highlights.LongestSession.Should().NotBeNull();
        highlights.LongestSession!.MessagesCount.Should().Be(4);
        highlights.LongestSession.FirstMessageId.Should().Be("c");

        highlights.LongestMonologueLength.Should().Be(3);
        highlights.LongestMonologueUser.Should().Be("Alice A");

        highlights.LongestStreak!.PeriodDuration.Should().Be(2);
    }

    [Fact]
    public void Highlights_TopWord_PicksMostUsedLongWord()
    {
        // Arrange — "weekend" wins; "ok", more frequent but shorter than three letters, is ignored.
        var messages = new List<Message>
        {
            Message("u1", "weekend weekend plans ok ok", new DateTime(2024, 1, 1, 9, 0, 0)),
            Message("u2", "weekend ok ok", new DateTime(2024, 1, 1, 9, 1, 0)),
        };
        var users = TestUsers.AliceAndBob();

        // Act
        var highlights = Build(messages, users);

        // Assert
        highlights.TopWords.Should().ContainSingle();
        highlights.TopWords[0].Word.Should().Be("weekend");
        highlights.TopWords[0].Count.Should().Be(3);
    }

    [Fact]
    public void Highlights_TopWord_CountsThreeLetterWords()
    {
        // Arrange
        var messages = new List<Message>
        {
            Message("u1", "net net weekend", new DateTime(2024, 1, 1, 9, 0, 0)),
            Message("u2", "net weekend", new DateTime(2024, 1, 1, 9, 1, 0)),
        };
        var users = TestUsers.AliceAndBob();

        // Act
        var highlights = Build(messages, users);

        // Assert
        highlights.TopWords[0].Word.Should().Be("net");
        highlights.TopWords[0].Count.Should().Be(3);
    }

    [Fact]
    public void Highlights_TopWord_LeavesOutLinks_AsTheWordsTabDoes()
    {
        // Arrange
        var messages = new List<Message>
        {
            Message("u1", "orchid orchid", new DateTime(2024, 1, 1, 9, 0, 0)),
            Message("u2", "https://example.com/path https://example.com/path https://example.com/path", new DateTime(2024, 1, 1, 9, 1, 0)),
        };

        // Act
        var highlights = Build(messages, TestUsers.AliceAndBob());

        // Assert
        highlights.TopWords[0].Word.Should().Be("orchid");
        highlights.TopWords[0].Count.Should().Be(2);
    }

    [Fact]
    public void Highlights_TopEmoji_CountsOwnText_AndBreaksTiesOrdinally()
    {
        // Arrange — 🔥 and 😀 tie on two own uses; the forwarded ones do not count.
        var forwarded = Message("u2", "😀 😀 😀", new DateTime(2024, 1, 1, 9, 2, 0));
        forwarded.IsForwarded = true;
        var messages = new List<Message>
        {
            Message("u1", "🔥 nice 😀 https://example.com/path", new DateTime(2024, 1, 1, 9, 0, 0)),
            Message("u2", "😀 again 🔥", new DateTime(2024, 1, 1, 9, 1, 0)),
            forwarded,
        };

        // Act
        var highlights = Build(messages, TestUsers.AliceAndBob());

        // Assert
        highlights.TopEmoji.Should().NotBeNull();
        highlights.TopEmoji!.Emoji.Should().Be("🔥");
        highlights.TopEmoji.Count.Should().Be(2);
    }

    [Fact]
    public void Highlights_TopWords_RankCommonWordsAheadOfTheFirstUncommonOne()
    {
        // Arrange
        var messages = new List<Message>
        {
            Message("u1", "меня меня меня weekend weekend", new DateTime(2024, 1, 1, 9, 0, 0)),
            Message("u2", "только только только plans", new DateTime(2024, 1, 1, 9, 1, 0)),
        };
        var users = TestUsers.AliceAndBob();

        // Act
        var highlights = Build(messages, users);

        // Assert
        highlights.TopWords.Select(word => word.Word).Should().Equal("меня", "только", "weekend");
        highlights.TopWords.WhereShown(showCommonWords: false, CommonWords.EveryLanguage).First().Word.Should().Be("weekend");
    }

    [Fact]
    public void Highlights_SurfaceNarrativeAndExtraRecords()
    {
        // Arrange — Monday opener, then a busy Wednesday with the longest message, two emojis and a 10-minute call.
        var messages = new List<Message>
        {
            Message("u1", "hi", new DateTime(2024, 1, 1, 9, 0, 0)),
            Message("u1", "this is clearly the longest message here", new DateTime(2024, 1, 3, 10, 0, 0)),
            Message("u2", "ok 😂", new DateTime(2024, 1, 3, 10, 1, 0)),
            Message("u1", "😂 yay", new DateTime(2024, 1, 3, 10, 2, 0)),
            Call("u2", new DateTime(2024, 1, 3, 10, 3, 0), durationSeconds: 600),
        };
        var users = TestUsers.AliceAndBob();

        // Act
        var highlights = Build(messages, users);

        // Assert
        highlights.FirstMessage!.MessageId.Should().Be("hi");
        highlights.FirstMessage.Date.Should().Be(new DateTime(2024, 1, 1, 9, 0, 0));
        highlights.FirstMessage.Username.Should().Be("Alice A");
        highlights.FirstMessage.TextPreview.Should().Be("hi");
        highlights.CommunicationDays.Should().Be(3);

        highlights.BusiestWeekday!.Day.Should().Be(DayOfWeek.Wednesday);
        highlights.BusiestWeekday.MessagesCount.Should().Be(4);

        highlights.LongestMessage.Should().NotBeNull();
        highlights.LongestMessage!.MessageId.Should().Be("this is clearly the longest message here");
        highlights.LongestMessage.Chars.Should().Be("this is clearly the longest message here".Length);
        highlights.LongestMessage.Username.Should().Be("Alice A");

        highlights.TopEmoji.Should().NotBeNull();
        highlights.TopEmoji!.Emoji.Should().Be("😂");
        highlights.TopEmoji.Count.Should().Be(2);

        highlights.LongestCallSeconds.Should().Be(600);
        highlights.LongestCall.Should().NotBeNull();
        highlights.LongestCall!.Type.Should().Be(CallType.AudioCall);
        highlights.LongestCall.Username.Should().Be("Bob B");
        highlights.LongestCall.Date.Should().Be(new DateTime(2024, 1, 3, 10, 3, 0));
    }

    [Fact]
    public void Highlights_TopEmoji_LeavesOutForwardedText_AsTheWordsTabDoes()
    {
        // Arrange
        var forwarded = Message("u1", "😂😂😂", new DateTime(2024, 1, 1, 9, 2, 0));
        forwarded.IsForwarded = true;
        var messages = new List<Message>
        {
            Message("u1", "ok 👍", new DateTime(2024, 1, 1, 9, 0, 0)),
            Message("u2", "😂", new DateTime(2024, 1, 1, 9, 1, 0)),
            forwarded,
            Message("u2", "👍", new DateTime(2024, 1, 1, 9, 3, 0)),
        };
        var users = TestUsers.AliceAndBob();

        // Act
        var highlights = Build(messages, users);

        // Assert
        highlights.TopEmoji!.Emoji.Should().Be("👍");
        highlights.TopEmoji.Count.Should().Be(2);
    }

    [Fact]
    public void Highlights_LongestCall_SkipsGroupAndUnansweredCalls()
    {
        // Arrange
        var messages = new List<Message>
        {
            Message("u1", "hi", new DateTime(2024, 1, 1, 9, 0, 0)),
            Call("u1", new DateTime(2024, 1, 1, 9, 1, 0), durationSeconds: 0),
            Call("u2", new DateTime(2024, 1, 2, 9, 0, 0), durationSeconds: 120, CallType.VideoCall),
            Call("u1", new DateTime(2024, 1, 3, 9, 0, 0), durationSeconds: 900, CallType.GroupCall),
        };
        var users = TestUsers.AliceAndBob();

        // Act
        var highlights = Build(messages, users);

        // Assert
        highlights.LongestCall.Should().NotBeNull();
        highlights.LongestCall!.Seconds.Should().Be(120);
        highlights.LongestCall.Type.Should().Be(CallType.VideoCall);
        highlights.LongestCall.Username.Should().Be("Bob B");
    }

    [Fact]
    public void Highlights_LongestCall_IgnoresHowLongAMissedCallRang()
    {
        // Arrange
        var missed = Call("u1", new DateTime(2024, 1, 1, 9, 1, 0), durationSeconds: 600);
        missed.Call.DiscardReason = CallDiscardReason.Missed;
        var messages = new List<Message>
        {
            missed,
            Call("u2", new DateTime(2024, 1, 2, 9, 0, 0), durationSeconds: 120),
        };

        // Act
        var highlights = Build(messages, TestUsers.AliceAndBob());

        // Assert
        highlights.LongestCall!.Seconds.Should().Be(120);
    }

    [Fact]
    public void Highlights_LongestCall_IsAbsentWithoutACompletedCall()
    {
        // Arrange
        var messages = new List<Message>
        {
            Message("u1", "hi", new DateTime(2024, 1, 1, 9, 0, 0)),
            Call("u2", new DateTime(2024, 1, 1, 9, 1, 0), durationSeconds: 0),
        };
        var users = TestUsers.AliceAndBob();

        // Act
        var highlights = Build(messages, users);

        // Assert
        highlights.LongestCall.Should().BeNull();
        highlights.LongestCallSeconds.Should().Be(0);
    }

    [Fact]
    public void Highlights_FirstMessage_SkipsLeadingServiceEvent()
    {
        // Arrange
        var messages = new List<Message>
        {
            Service("created", new DateTime(2024, 1, 1, 8, 0, 0)),
            Message("u1", "first real message", new DateTime(2024, 1, 1, 9, 0, 0)),
            Message("u2", "second", new DateTime(2024, 1, 2, 9, 0, 0)),
        };
        var users = TestUsers.AliceAndBob();

        // Act
        var highlights = Build(messages, users);

        // Assert
        highlights.FirstMessage!.MessageId.Should().Be("first real message");
        highlights.FirstMessage.Date.Should().Be(new DateTime(2024, 1, 1, 9, 0, 0));
        highlights.FirstMessage.UserId.Should().Be("u1");
        highlights.FirstMessage.Username.Should().Be("Alice A");
    }

    [Fact]
    public void Highlights_MostReacted_PicksHighestReactionSum_WithDeterministicTieBreak()
    {
        // Arrange
        var messages = new List<Message>
        {
            Reacted("low", "u1", new DateTime(2024, 1, 1, 9, 0, 0), React("👍", 2)),
            Reacted("tieEarly", "u1", new DateTime(2024, 1, 1, 9, 1, 0), React("👍", 3), React("❤️", 2)),
            Reacted("tieLate", "u2", new DateTime(2024, 1, 1, 9, 2, 0), React("🔥", 5)),
        };
        var users = TestUsers.AliceAndBob();

        // Act
        var highlights = Build(messages, users);

        // Assert
        highlights.MostReactedMessage.Should().NotBeNull();
        highlights.MostReactedMessage!.MessageId.Should().Be("tieEarly");
        highlights.MostReactedMessage.ReactionsCount.Should().Be(5);
        highlights.MostReactedMessage.Date.Should().Be(new DateTime(2024, 1, 1, 9, 1, 0));
        highlights.MostReactedMessage.Username.Should().Be("Alice A");
        highlights.MostReactedMessage.TextPreview.Should().Be("tieEarly");
    }

    [Fact]
    public void Highlights_MostActiveMember_CountsTopAuthor_IgnoringServiceMessages()
    {
        // Arrange
        var messages = new List<Message>
        {
            Reacted("a", "u1", new DateTime(2024, 1, 1, 9, 0, 0)),
            Reacted("b", "u1", new DateTime(2024, 1, 1, 9, 1, 0)),
            Reacted("c", "u1", new DateTime(2024, 1, 1, 9, 2, 0)),
            Reacted("d", "u2", new DateTime(2024, 1, 1, 9, 3, 0)),
            Reacted("svc", string.Empty, new DateTime(2024, 1, 1, 9, 4, 0)),
        };
        var users = TestUsers.AliceAndBob();

        // Act
        var highlights = Build(messages, users);

        // Assert
        highlights.MostActiveMember.Should().NotBeNull();
        highlights.MostActiveMember!.UserId.Should().Be("u1");
        highlights.MostActiveMember.Username.Should().Be("Alice A");
        highlights.MostActiveMember.MessagesCount.Should().Be(3);
    }

    [Fact]
    public void Highlights_LiveliestDay_CountsDistinctAuthors_NotMessages()
    {
        // Arrange & Act
        var day1 = new DateTime(2024, 1, 1);
        var day2 = new DateTime(2024, 1, 2);
        var messages = new List<Message>
        {
            Reacted("a1", "u1", day1.AddHours(9)),
            Reacted("a2", "u1", day1.AddHours(10)),
            Reacted("a3", "u1", day1.AddHours(11)),
            Reacted("a4", "u1", day1.AddHours(12)),
            Reacted("a5", "u1", day1.AddHours(13)),
            Reacted("b1", "u1", day2.AddHours(9)),
            Reacted("b2", "u2", day2.AddHours(10)),
            Reacted("b3", "u3", day2.AddHours(11)),
        };
        var users = TestUsers.AliceBobCara();

        var highlights = Build(messages, users);

        // Assert
        highlights.BiggestDay!.Date.Should().Be(day1);
        highlights.BiggestDay.MessagesCount.Should().Be(5);

        highlights.LiveliestDay.Should().NotBeNull();
        highlights.LiveliestDay!.Date.Should().Be(day2);
        highlights.LiveliestDay.DistinctAuthors.Should().Be(3);
        highlights.LiveliestDay.MessagesCount.Should().Be(3);
    }

    [Fact]
    public void Highlights_GroupSuperlatives_AreNull_WhenNoAuthoredOrReactedMessages()
    {
        // Arrange
        var messages = new List<Message>
        {
            Reacted("svc1", string.Empty, new DateTime(2024, 1, 1, 9, 0, 0)),
            Reacted("svc2", string.Empty, new DateTime(2024, 1, 1, 9, 1, 0)),
        };
        var users = TestUsers.AliceAndBob();

        // Act
        var highlights = Build(messages, users);

        // Assert
        highlights.MostReactedMessage.Should().BeNull();
        highlights.MostActiveMember.Should().BeNull();
        highlights.LiveliestDay.Should().BeNull();
    }

    [Fact]
    public void Highlights_EmptyMessages_LeaveEveryRecordOut()
    {
        // Arrange & Act
        var highlights = Build([], TestUsers.AliceAndBob());

        // Assert
        highlights.BiggestDay.Should().BeNull();
        highlights.BusiestHour.Should().BeNull();
        highlights.FirstMessage.Should().BeNull();
        highlights.BusiestWeekday.Should().BeNull();
        highlights.LongestStreak.Should().BeNull();
        highlights.LongestSilence.Should().BeNull();
    }

    [Fact]
    public void Highlights_BiggestDay_PointsAtTheDaysEarliestMessage_WhateverTheInputOrder()
    {
        // Arrange — the busy day's messages arrive out of order; its earliest is "early".
        var day = new DateTime(2024, 1, 2);
        var messages = new List<Message>
        {
            Reacted("late", "u1", day.AddHours(18)),
            Reacted("early", "u2", day.AddHours(8)),
            Reacted("noon", "u1", day.AddHours(12)),
            Reacted("other", "u2", day.AddDays(1).AddHours(9)),
        };

        // Act
        var highlights = Build(messages, TestUsers.AliceAndBob());

        // Assert
        highlights.BiggestDay!.Date.Should().Be(day);
        highlights.BiggestDay.FirstMessageId.Should().Be("early");
    }

    [Fact]
    public void Highlights_BiggestDay_TieGoesToTheEarlierDay_WhateverTheInputOrder()
    {
        // Arrange — two days with two messages each; the later day arrives first.
        var day = new DateTime(2024, 1, 2);
        var messages = new List<Message>
        {
            Reacted("later-a", "u1", day.AddDays(1).AddHours(9)),
            Reacted("later-b", "u2", day.AddDays(1).AddHours(10)),
            Reacted("earlier-a", "u1", day.AddHours(9)),
            Reacted("earlier-b", "u2", day.AddHours(10)),
        };

        // Act
        var highlights = Build(messages, TestUsers.AliceAndBob());

        // Assert
        highlights.BiggestDay!.Date.Should().Be(day);
        highlights.BiggestDay.FirstMessageId.Should().Be("earlier-a");
    }

    [Fact]
    public void Highlights_LongestMonologue_TieGoesToTheOrdinallyFirstMember_NotToTheOneWithMoreMonologues()
    {
        // Arrange — u2 holds two three-message monologues, u1 one as long.
        var start = new DateTime(2024, 1, 1, 9, 0, 0);
        string[] authors = ["u2", "u2", "u2", "u1", "u1", "u1", "u2", "u2", "u2"];
        var messages = authors
            .Select((fromId, index) => Message(fromId, "m" + index, start.AddMinutes(index)))
            .ToList();

        // Act
        var highlights = Build(messages, TestUsers.AliceAndBob());

        // Assert
        highlights.LongestMonologueLength.Should().Be(3);
        highlights.LongestMonologueUser.Should().Be("Alice A");
    }

    [Fact]
    public void Highlights_BiggestDay_GathersTheNightIntoTheEveningItContinues()
    {
        // Arrange — three evening messages run on past midnight; the next calendar day has two daytime ones.
        var evening = new DateTime(2024, 1, 1, 21, 0, 0);
        var messages = new List<Message>
        {
            Message("u1", "a", evening),
            Message("u2", "b", evening.AddHours(1)),
            Message("u1", "c", evening.AddHours(2)),
            Message("u2", "d", evening.AddHours(3).AddMinutes(30)),
            Message("u1", "e", evening.AddHours(4)),
            Message("u2", "f", evening.AddHours(5)),
            Message("u1", "g", evening.AddHours(15)),
            Message("u2", "h", evening.AddHours(16)),
        };

        // Act
        var withBoundary = Build(messages, TestUsers.AliceAndBob(), DayBoundary.Default);
        var atMidnight = Build(messages, TestUsers.AliceAndBob(), DayBoundary.Midnight);

        // Assert
        withBoundary.BiggestDay!.Date.Should().Be(new DateTime(2024, 1, 1));
        withBoundary.BiggestDay.MessagesCount.Should().Be(6);
        withBoundary.BiggestDay.FirstMessageId.Should().Be("a");
        atMidnight.BiggestDay!.Date.Should().Be(new DateTime(2024, 1, 2));
        atMidnight.BiggestDay.MessagesCount.Should().Be(5);
    }

    [Fact]
    public void Highlights_LiveliestDay_CountsTheNightsAuthorsWithTheEvening()
    {
        // Arrange — u1 and u2 talk in the evening, u3 joins after midnight, u1 writes again at noon.
        var evening = new DateTime(2024, 1, 1, 21, 0, 0);
        var messages = new List<Message>
        {
            Message("u1", "a", evening),
            Message("u2", "b", evening.AddHours(1)),
            Message("u3", "c", evening.AddHours(4)),
            Message("u1", "d", evening.AddHours(15)),
        };

        // Act
        var withBoundary = Build(messages, TestUsers.AliceBobCara(), DayBoundary.Default);
        var atMidnight = Build(messages, TestUsers.AliceBobCara(), DayBoundary.Midnight);

        // Assert
        withBoundary.LiveliestDay!.Date.Should().Be(new DateTime(2024, 1, 1));
        withBoundary.LiveliestDay.DistinctAuthors.Should().Be(3);
        atMidnight.LiveliestDay!.DistinctAuthors.Should().Be(2);
    }

    private static HighlightsStatistics Build(List<Message> messages, List<User> users, DayBoundary? dayBoundary = null) =>
        Analyses.Highlights(messages, users, dayBoundary);

    private static Message Reacted(string id, string fromId, DateTime date, params Reaction[] reactions) => new()
    {
        MessageId = id,
        FromId = fromId,
        Date = date,
        Text = id,
        Reactions = [.. reactions],
    };

    private static Message Message(string fromId, string text, DateTime date) => new()
    {
        MessageId = text,
        FromId = fromId,
        Date = date,
        Text = text,
    };

    private static Message Service(string id, DateTime date) => new()
    {
        MessageId = id,
        FromId = string.Empty,
        Date = date,
        ServiceAction = new MessageServiceAction { Type = MembershipEventType.Joined },
    };

    private static Message Call(string fromId, DateTime date, int durationSeconds, CallType type = CallType.AudioCall) => new()
    {
        MessageId = Guid.NewGuid().ToString(),
        FromId = fromId,
        Date = date,
        Text = string.Empty,
        Call = new Call { Type = type, Duration = durationSeconds },
    };
}
