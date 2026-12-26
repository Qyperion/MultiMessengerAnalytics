using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Dialog;

public sealed class DialogAnalysisSliceTests
{
    private const string AnnaId = "anna";
    private const string BorisId = "boris";

    private static readonly List<User> Users =
    [
        new() { Id = AnnaId, FirstName = "Anna" },
        new() { Id = BorisId, FirstName = "Boris" },
    ];

    // Boris opens the slice, although Anna opened the history.
    private static readonly List<Message> SliceMessages =
    [
        Msg("m1", BorisId, new DateTime(2025, 3, 10, 9, 0, 0)),
        Msg("m2", AnnaId, new DateTime(2025, 3, 10, 9, 5, 0)),
        Msg("m3", BorisId, new DateTime(2025, 3, 12, 9, 0, 0)),
        Msg("m4", AnnaId, new DateTime(2025, 6, 20, 18, 0, 0)),
    ];

    [Fact]
    public void ParticipantOrder_KeepsTheHistoryOrder_WhenTheOtherParticipantWritesFirst()
    {
        // Act
        var slice = Build(participantOrder: [AnnaId, BorisId]);

        // Assert
        ParticipantIds(slice).Should().Equal(AnnaId, BorisId);
        slice.Users.Select(user => user.Id).Should().Equal(AnnaId, BorisId);
    }

    [Fact]
    public void WithoutParticipantOrder_ParticipantsFollowTheirFirstMessage()
    {
        // Act
        var slice = Build();

        // Assert
        ParticipantIds(slice).Should().Equal(BorisId, AnnaId);
    }

    [Fact]
    public void ParticipantOrder_PutsAuthorsItDoesNotName_AfterTheNamedOnes_InFirstMessageOrder()
    {
        // Arrange
        var messages = SliceMessages
            .Prepend(Msg("m0", "carl", new DateTime(2025, 3, 9, 9, 0, 0)))
            .ToList();

        // Act
        var slice = new DialogAnalysisResult("d", "Dialog", messages, Users, new StatisticsConfiguration(),
            DialogKind.Group, participantOrder: [AnnaId, BorisId]);

        // Assert
        ParticipantIds(slice).Should().Equal(AnnaId, BorisId, "carl");
    }

    [Fact]
    public void Window_SpansTheDialogDayCounts_OverTheWindowDays()
    {
        // Arrange
        var year = new TimePeriod(new DateTime(2025, 1, 1), new DateTime(2025, 12, 31));

        // Act
        var slice = Build(window: year);

        // Assert
        var dates = AggregateDates(slice);
        dates.CommunicationDuration.Should().Be(365);
        dates.DaysWithMessages.Should().Be(3);
        dates.DaysWithoutMessages.Should().Be(362);
        dates.AvgMessageCountPerDay.Should().BeApproximately(4.0 / 365, 1e-9);
        dates.MaxPeriodWithoutMessages!.StartOfPeriod.Should().Be(new DateTime(2025, 6, 21));
        dates.MaxPeriodWithoutMessages.EndOfPeriod.Should().Be(new DateTime(2025, 12, 31));
        dates.TopPeriodsWithoutMessages.Should().Contain(new TimePeriod(new DateTime(2025, 1, 1), new DateTime(2025, 3, 9)));
        dates.FirstMessageDate.Should().Be(new DateTime(2025, 3, 10, 9, 0, 0));
        dates.LastMessageDate.Should().Be(new DateTime(2025, 6, 20, 18, 0, 0));
        slice.Highlights.CommunicationDays.Should().Be(365);
    }

    [Fact]
    public void Window_LeavesEachParticipant_SpanningTheirOwnMessages()
    {
        // Arrange
        var year = new TimePeriod(new DateTime(2025, 1, 1), new DateTime(2025, 12, 31));

        // Act
        var windowed = Build(window: year);
        var plain = Build();

        // Assert
        DatesOf(windowed, AnnaId).CommunicationDuration.Should().Be(DatesOf(plain, AnnaId).CommunicationDuration);
        DatesOf(windowed, BorisId).CommunicationDuration.Should().Be(DatesOf(plain, BorisId).CommunicationDuration);
    }

    [Fact]
    public void Window_NarrowerThanTheMessages_IsWidenedToCoverThem()
    {
        // Arrange
        var april = new TimePeriod(new DateTime(2025, 4, 1), new DateTime(2025, 4, 30));

        // Act
        var slice = Build(window: april);

        // Assert
        var dates = AggregateDates(slice);
        dates.CommunicationDuration.Should().Be((new DateTime(2025, 6, 20) - new DateTime(2025, 3, 10)).Days + 1);
        dates.DaysWithoutMessages.Should().Be(dates.CommunicationDuration - dates.DaysWithMessages);
    }

    [Fact]
    public void WithoutWindow_TheDialogSpansItsFirstToLastMessage_AsBefore()
    {
        // Act
        var slice = Build();

        // Assert
        var dates = AggregateDates(slice);
        var standalone = new DateStatistics(new MessagesCache(SliceMessages), DayBoundary.Default);
        dates.CommunicationDuration.Should().Be(103);
        dates.CommunicationDuration.Should().Be(standalone.CommunicationDuration);
        dates.DaysWithoutMessages.Should().Be(standalone.DaysWithoutMessages);
        dates.AvgMessageCountPerDay.Should().Be(standalone.AvgMessageCountPerDay);
        dates.MaxPeriodWithoutMessages.Should().Be(standalone.MaxPeriodWithoutMessages);
        slice.Highlights.CommunicationDays.Should().Be(103);
    }

    private static DialogAnalysisResult Build(IReadOnlyList<string>? participantOrder = null, TimePeriod? window = null) =>
        new("d", "Dialog", SliceMessages, Users, new StatisticsConfiguration(), DialogKind.Private,
            participantOrder: participantOrder, window: window);

    private static IEnumerable<string> ParticipantIds(DialogAnalysisResult result) =>
        result.UsersStatistics.Where(stats => stats.User is not null).Select(stats => stats.MemberId);

    private static DateStatistics AggregateDates(DialogAnalysisResult result) =>
        result.UsersStatistics.Single(stats => stats.User is null).DateStatistics;

    private static DateStatistics DatesOf(DialogAnalysisResult result, string userId) =>
        result.UsersStatistics.Single(stats => stats.User?.Id == userId).DateStatistics;

    private static Message Msg(string id, string fromId, DateTime date) =>
        new() { MessageId = id, FromId = fromId, Date = date, Text = "hello there" };
}
