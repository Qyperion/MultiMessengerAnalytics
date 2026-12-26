using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Takeaways;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Takeaways.KeyTakeawaysCorpus;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Takeaways;

public sealed class KeyTakeawaysGroupTests
{
    // "f" is left out, so a group can have an author who is no longer a member.
    private static readonly List<User> GroupUsers =
    [
        .. TwoUsers,
        new() { Id = "c", FirstName = "Carol" },
        new() { Id = "d", FirstName = "Dave" },
        new() { Id = "e", FirstName = "Eve" },
    ];

    [Fact]
    public void Group_FullHistory_ListsTakeawaysInReadingOrder()
    {
        // Arrange — 2022 ×60, 2023 ×100, 2024 ×150, with 16 replies: past 5 % of the 310 messages.
        var hour = TimeSpan.FromHours(1);
        var messages = Run(new DateTime(2022, 3, 1), hour, ("a", 30), ("b", 20), ("c", 10));
        messages.AddRange(Run(new DateTime(2023, 3, 1), hour, ("a", 50), ("b", 30), ("c", 20)));
        messages.AddRange(Run(new DateTime(2024, 3, 1), hour, ("a", 70), ("b", 50), ("c", 30)));
        Reply(messages, fromId: "b", toId: "a", count: 16);

        // Act
        var takeaways = GroupTakeaways(messages);

        // Assert
        takeaways.Select(takeaway => takeaway.GetType()).Should().Equal(
            typeof(GroupVolumeTakeaway), typeof(GroupResponseTakeaway), typeof(GroupRhythmTakeaway),
            typeof(YearChangeTakeaway));
    }

    [Theory]
    [InlineData(199, false)]
    [InlineData(200, true)]
    public void Group_MessagesFloor_GatesTheWholeList(int messagesCount, bool expectTakeaways)
    {
        // Arrange
        var messages = Run(Start, FourHours, ("a", messagesCount - 80), ("b", 40), ("c", 40));

        // Act
        var takeaways = GroupTakeaways(messages);

        // Assert
        takeaways.Any().Should().Be(expectTakeaways);
    }

    [Theory]
    [InlineData(29, false)]
    [InlineData(30, true)]
    public void Group_HistoryDaysFloor_GatesTheWholeList(int historyDays, bool expectTakeaways)
    {
        // Arrange — 199 messages inside the first day, the last one on the history's final day.
        var messages = Run(Start.Date, TimeSpan.FromMinutes(1), ("a", 100), ("b", 50), ("c", 49));
        messages.Add(Message("last", "c", Start.Date.AddDays(historyDays - 1)));

        // Act
        var takeaways = GroupTakeaways(messages);

        // Assert
        takeaways.Any().Should().Be(expectTakeaways);
    }

    [Fact]
    public void Group_TwoAuthors_KeepsOnlyTheTakeawaysThatNeedNoRanking()
    {
        // Arrange
        var messages = Run(Start, FourHours, ("a", 120), ("b", 80));
        Reply(messages, fromId: "b", toId: "a", count: 40);

        // Act
        var takeaways = GroupTakeaways(messages);

        // Assert
        takeaways.Should().ContainSingle().Which.Should().BeOfType<GroupRhythmTakeaway>();
    }

    [Fact]
    public void GroupVolume_NamesTheLeaderAndItsShareOfAllMessages()
    {
        // Arrange
        var messages = Run(Start, FourHours, ("a", 50), ("b", 90), ("c", 60));

        // Act
        var volume = GroupTakeaways(messages).OfType<GroupVolumeTakeaway>().Single();

        // Assert
        volume.Should().Be(new GroupVolumeTakeaway(
            "b", LeaderShare: 45, HalfOfMessagesAuthorsCount: 2, MembersCount: 3, SilentMembersCount: null));
    }

    [Theory]
    [InlineData(100, 1)]
    [InlineData(99, 2)]
    public void GroupVolume_HalfOfMessages_ComesFromTheFewestBusiestAuthors(int leaderMessages, int expectedAuthors)
    {
        // Arrange — of 200 messages, the leader alone carries exactly half, then one message short of it.
        var messages = Run(Start, FourHours, ("a", leaderMessages), ("b", 160 - leaderMessages), ("c", 40));

        // Act
        var volume = GroupTakeaways(messages).OfType<GroupVolumeTakeaway>().Single();

        // Assert
        volume.LeaderId.Should().Be("a");
        volume.HalfOfMessagesAuthorsCount.Should().Be(expectedAuthors);
    }

    [Theory]
    [InlineData("a b c d e", 6, 2)]
    [InlineData("a b c", 4, 0)]
    [InlineData("", 4, null)]
    public void GroupVolume_CountsSilentMembers_OnlyAgainstARoster(
        string rosterIds, int expectedMembers, int? expectedSilentMembers)
    {
        // Arrange — "f" writes but has left the roster; "d" and "e" are on it and never write.
        var messages = Run(Start, FourHours, ("a", 80), ("b", 60), ("c", 40), ("f", 20));
        var roster = rosterIds
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(id => new ChatMember(id, JoinedDate: null, InviterUserId: null, ChatMemberRank.Member))
            .ToList();

        // Act
        var volume = GroupTakeaways(messages, roster).OfType<GroupVolumeTakeaway>().Single();

        // Assert
        volume.MembersCount.Should().Be(expectedMembers);
        volume.SilentMembersCount.Should().Be(expectedSilentMembers);
    }

    [Fact]
    public void GroupVolume_CountsOnlyMessagesWithAnAuthor()
    {
        // Arrange — 200 authored messages and 50 authorless ones (joins, leaves, renames).
        var messages = Run(Start, FourHours, ("a", 100), ("b", 60), ("c", 40));
        messages.AddRange(Run(Start.AddMinutes(1), TimeSpan.FromHours(6), (string.Empty, 50)));

        // Act
        var volume = GroupTakeaways(messages).OfType<GroupVolumeTakeaway>().Single();

        // Assert
        volume.Should().Be(new GroupVolumeTakeaway(
            "a", LeaderShare: 50, HalfOfMessagesAuthorsCount: 1, MembersCount: 3, SilentMembersCount: null));
    }

    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    public void GroupResponse_NeedsResponsesOnFivePercentOfMessages(int reactionsCount, bool expectTakeaway)
    {
        // Arrange — of 200 messages: 4.5 % and 5 %.
        var messages = Run(Start, FourHours, ("a", 100), ("b", 60), ("c", 40));
        React(messages, toId: "b", reactionsCount);

        // Act
        var takeaways = GroupTakeaways(messages);

        // Assert
        takeaways.OfType<GroupVolumeTakeaway>().Should().ContainSingle();
        takeaways.OfType<GroupResponseTakeaway>().Any().Should().Be(expectTakeaway);
    }

    [Fact]
    public void GroupResponse_NamesTheMostRespondedMember_NotTheMostWriting()
    {
        // Arrange — b collects 6 reactions and 2 replies (8), a, who writes the most, 3 and 4 (7).
        var messages = Run(Start, FourHours, ("a", 100), ("b", 60), ("c", 40));
        React(messages, toId: "b", count: 6);
        Reply(messages, fromId: "a", toId: "b", count: 2);
        React(messages, toId: "a", count: 3);
        Reply(messages, fromId: "c", toId: "a", count: 4);

        // Act
        var response = GroupTakeaways(messages).OfType<GroupResponseTakeaway>().Single();

        // Assert
        response.Should().Be(new GroupResponseTakeaway("b", ReceivedReactions: 6, ReceivedReplies: 2));
    }

    [Theory]
    [InlineData(12, 0)]
    [InlineData(0, 12)]
    public void GroupResponse_CountsReactionsAndRepliesAlike(int reactionsCount, int repliesCount)
    {
        // Arrange
        var messages = Run(Start, FourHours, ("a", 100), ("b", 60), ("c", 40));
        React(messages, toId: "c", reactionsCount);
        Reply(messages, fromId: "a", toId: "c", repliesCount);

        // Act
        var response = GroupTakeaways(messages).OfType<GroupResponseTakeaway>().Single();

        // Assert
        response.Should().Be(new GroupResponseTakeaway("c", reactionsCount, repliesCount));
    }

    [Fact]
    public void GroupRhythm_ReportsBusiestSlotLiveliestDayAndLongestSilence()
    {
        // Arrange — Monday 1 Jan: a, b and c (130); Friday 2 Feb: a and d (60); Saturday 10 Feb: b (10). All at 10:00.
        var halfMinute = TimeSpan.FromSeconds(30);
        var messages = Run(new DateTime(2024, 1, 1, 10, 0, 0), halfMinute, ("a", 60), ("b", 60), ("c", 10));
        messages.AddRange(Run(new DateTime(2024, 2, 2, 10, 0, 0), halfMinute, ("a", 30), ("d", 30)));
        messages.AddRange(Run(new DateTime(2024, 2, 10, 10, 0, 0), halfMinute, ("b", 10)));

        // Act
        var rhythm = GroupTakeaways(messages).OfType<GroupRhythmTakeaway>().Single();

        // Assert
        rhythm.Should().Be(new GroupRhythmTakeaway(
            DayOfWeek.Monday,
            BusiestHour: 10,
            new LiveliestDay(new DateOnly(2024, 1, 1), AuthorsCount: 3),
            LongestSilence: new TimePeriod(new DateTime(2024, 1, 2), new DateTime(2024, 2, 1)),
            LastMessageDay: new DateOnly(2024, 2, 10)));
    }

    [Fact]
    public void GroupRhythm_LiveliestDayWithEveryAuthor_IsNotNamed()
    {
        // Arrange — all three write on the first day.
        var messages = Run(Start.Date, TimeSpan.FromMinutes(1), ("a", 1), ("b", 1), ("c", 1));
        messages.AddRange(Run(Start.AddDays(1), FourHours, ("a", 120), ("b", 77)));

        // Act
        var rhythm = GroupTakeaways(messages).OfType<GroupRhythmTakeaway>().Single();

        // Assert
        rhythm.LiveliestDay.Should().BeNull();
    }

    [Fact]
    public void GroupYearChange_CountsTheAuthorsOfBothYears()
    {
        // Arrange — 2023: four authors, 100 messages; 2024: two authors, 250 messages.
        var hour = TimeSpan.FromHours(1);
        var messages = Run(new DateTime(2022, 3, 1), hour, ("a", 20), ("b", 20), ("c", 10));
        messages.AddRange(Run(new DateTime(2023, 3, 1), hour, ("a", 40), ("b", 30), ("c", 20), ("d", 10)));
        messages.AddRange(Run(new DateTime(2024, 3, 1), hour, ("a", 150), ("b", 100)));

        // Act
        var change = GroupTakeaways(messages).OfType<YearChangeTakeaway>().Single();

        // Assert
        change.Should().Be(new YearChangeTakeaway(
            2024, 250, 2023, 100, IsLatestYear: true, DifferenceDegree.Marked, new YearAuthors(2, 4)));
    }

    [Theory]
    [InlineData(59, false)]
    [InlineData(60, true)]
    public void GroupYearChange_NeedsEnoughMessagesInTheTwoComparedYears(int latestYearMessages, bool expectTakeaway)
    {
        // Arrange — 2024 against 40 in 2023: 99 and 100 together; the opening 2022 only lifts the chat past its floors.
        var hour = TimeSpan.FromHours(1);
        var messages = Run(new DateTime(2022, 3, 1), hour, ("a", 80), ("b", 40), ("c", 30));
        messages.AddRange(Run(new DateTime(2023, 3, 1), hour, ("a", 20), ("b", 10), ("c", 10)));
        messages.AddRange(Run(new DateTime(2024, 3, 1), hour, ("a", latestYearMessages - 20), ("c", 20)));

        // Act
        var takeaways = GroupTakeaways(messages);

        // Assert
        takeaways.OfType<GroupRhythmTakeaway>().Should().ContainSingle();
        takeaways.OfType<YearChangeTakeaway>().Any().Should().Be(expectTakeaway);
    }

    private static IReadOnlyList<Takeaway> GroupTakeaways(List<Message> messages, List<ChatMember>? roster = null) =>
        new KeyTakeaways(
                new DialogAnalysisResult(
                    "g", "Group", messages, GroupUsers, new StatisticsConfiguration(), DialogKind.Group, roster))
            .Items;

    private static void Reply(List<Message> messages, string fromId, string toId, int count)
    {
        string targetId = messages.First(message => message.FromId == toId).MessageId;
        foreach (var message in messages.Where(message => message.FromId == fromId).Take(count))
            message.ReplyToMessageId = targetId;
    }

    private static void React(List<Message> messages, string toId, int count)
    {
        if (count > 0)
            messages.First(message => message.FromId == toId).Reactions.Add(new Reaction { Emoji = "👍", Count = count });
    }
}
