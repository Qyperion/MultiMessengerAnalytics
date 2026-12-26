using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Time;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services.Statistics;

public class PeriodSliceServiceTests
{
    private static readonly DateOnly Today = new(2026, 10, 15);

    [Fact]
    public void BuildPeriodSlice_KeepsOnlyMessagesInsideThePeriod_OfTheSameDialog()
    {
        // Arrange
        var source = Analyses.Private();
        var bounds = YearBounds(2022);

        // Act
        var slice = PeriodSliceService.BuildPeriodSlice(source, bounds, StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        slice.Should().NotBeNull();
        slice!.Messages.Should().OnlyContain(message => YearOfDay(message) == 2022);
        slice.Messages.Should().HaveCount(source.Messages.Count(message => YearOfDay(message) == 2022));
        slice.TargetDialogId.Should().Be(source.TargetDialogId);
        slice.TargetDialogName.Should().Be(source.TargetDialogName);
        slice.DialogKind.Should().Be(source.DialogKind);
    }

    [Fact]
    public void BuildPeriodSlice_KnowsWhatItsSourceKnows()
    {
        // Arrange
        var source = Analyses.Private().ToldOnly(ProviderData.ReplyLinks | ProviderData.Edits);

        // Act
        var slice = PeriodSliceService.BuildPeriodSlice(source, YearBounds(2022), StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        slice!.Configuration.KnownData.Should().Be(SourceData.ReplyLinks | SourceData.Edits);
        slice.Tells(SourceData.Albums).Should().BeFalse();
    }

    [Fact]
    public void BuildPeriodSlice_ForAPeriodWithoutMessages_ReturnsNull()
    {
        // Arrange
        var source = Analyses.Private();

        // Act
        var slice = PeriodSliceService.BuildPeriodSlice(source, YearBounds(2019), StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        slice.Should().BeNull();
    }

    [Fact]
    public void BuildPeriodSlice_ForAPeriodOfServiceMessagesAlone_ReturnsNull()
    {
        // Arrange
        var users = new List<User> { new() { Id = "anna", FirstName = "Anna" } };
        var messages = new List<Message>
        {
            TestMessages.Service("joined", new DateTime(2021, 5, 1, 12, 0, 0), new MessageServiceAction { Type = MembershipEventType.Joined }),
            TestMessages.Text("hello", "anna", new DateTime(2022, 5, 1, 12, 0, 0), "hello"),
        };
        var source = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var slice = PeriodSliceService.BuildPeriodSlice(source, YearBounds(2021), StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        slice.Should().BeNull();
    }

    [Fact]
    public void BuildPeriodSlice_OfAGroup_KeepsItsKindAndRoster()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(6);
        var roster = users.Select(user => new ChatMember(user.Id, null, null, ChatMemberRank.Member)).ToList();
        var source = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group, roster);
        var firstYear = messages.Min(message => message.Date).Year;

        // Act
        var slice = PeriodSliceService.BuildPeriodSlice(source, YearBounds(firstYear), StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        slice.Should().NotBeNull();
        slice!.DialogKind.Should().Be(DialogKind.Group);
        slice.Roster.Should().Equal(source.Roster);
    }

    [Fact]
    public void BuildPeriodSlice_OfAGroup_TakesForNewcomersOnlyThoseWhoJoinedInIt_ThoughTheRosterKeepsTheRest()
    {
        // Arrange
        var source = GroupWithRosterJoins();

        // Act
        var slice = PeriodSliceService.BuildPeriodSlice(source, YearBounds(2023), StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        slice!.Roster.Select(member => member.UserId).Should().Contain(["anna", "cleo"]);
        slice.MemberDynamics.Newcomers.Select(newcomer => newcomer.UserId).Should().Equal("dan", "eve");
        slice.MemberDynamics.Newcomers.Single(newcomer => newcomer.UserId == "dan").FirstMessageDate.Should().BeNull();
    }

    [Fact]
    public void BuildPeriodSlice_OfAGroup_CallsNeitherItsFoundersNorItsEarlierNewcomersNew()
    {
        // Arrange — "a" creates the group with "b" in 2021 and "c" joins two days later; in 2024 only "a" writes.
        var created = new DateTime(2021, 1, 10, 12, 0, 0);
        List<Message> messages =
        [
            TestMessages.Service("s1", created, new MessageServiceAction
            {
                Type = MembershipEventType.Joined, ActorUserId = "a", AffectedUserIds = ["a", "b"],
            }),
            Msg("m1", "b", created.AddHours(1)),
            TestMessages.Service("s2", created.AddDays(2), new MessageServiceAction
            {
                Type = MembershipEventType.Joined, ActorUserId = "c", AffectedUserIds = ["c"],
            }),
            Msg("m2", "c", created.AddDays(3)),
            Msg("m3", "a", new DateTime(2024, 5, 1, 12, 0, 0)),
        ];
        List<ChatMember> roster =
        [
            new("a", null, null, ChatMemberRank.Creator),
            new("b", created, "a", ChatMemberRank.Member),
            new("c", created.AddDays(2), null, ChatMemberRank.Member),
        ];
        var source = new DialogAnalysisResult(
            "g", "Group", messages, TestUsers.Named("a", "b", "c"), new StatisticsConfiguration(), DialogKind.Group, roster);

        // Act
        var slice = PeriodSliceService.BuildPeriodSlice(source, YearBounds(2024), StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        source.MemberDynamics.Newcomers.Should().ContainSingle().Which.UserId.Should().Be("c");
        slice!.MemberDynamics.Newcomers.Should().BeEmpty();
    }

    [Fact]
    public void BuildPeriodSlice_OfAGroup_CountsAJoinBeforeTheDayStart_WithTheDayBefore()
    {
        // Arrange
        var source = GroupWithRosterJoins();

        // Act
        var pastFour = PeriodSliceService.BuildPeriodSlice(
            source, YearBounds(2023), StatisticsSettings.Default with { DayStartHour = 4 }, TestContext.Current.CancellationToken);
        var pastMidnight = PeriodSliceService.BuildPeriodSlice(
            source, YearBounds(2023), StatisticsSettings.Default with { DayStartHour = 0 }, TestContext.Current.CancellationToken);

        // Assert
        pastFour!.MemberDynamics.Newcomers.Select(newcomer => newcomer.UserId).Should().Contain("eve");
        pastMidnight!.MemberDynamics.Newcomers.Select(newcomer => newcomer.UserId).Should().NotContain("eve");
    }

    [Fact]
    public void TheWholeHistory_KeepsEveryRosterJoinAsANewcomer()
    {
        // Act
        var source = GroupWithRosterJoins();

        // Assert
        source.MemberDynamics.Newcomers.Select(newcomer => newcomer.UserId).Should().Equal("anna", "dan", "eve", "cleo");
    }

    [Fact]
    public void BuildPeriodSlice_ReadsAPollsTurnout_AgainstEveryoneWhoWroteInTheChat()
    {
        // Arrange
        var users = Enumerable.Range(1, 6).Select(index => new User { Id = $"u{index}", FirstName = $"U{index}" }).ToList();
        List<Message> messages =
        [
            .. users.Select((user, index) => Msg($"old{index}", user.Id, new DateTime(2023, 5, 1 + index, 12, 0, 0))),
            Msg("new1", "u1", new DateTime(2024, 5, 1, 12, 0, 0)),
            Msg("new2", "u2", new DateTime(2024, 5, 2, 12, 0, 0)),
            new Message
            {
                MessageId = "poll",
                FromId = "u3",
                Date = new DateTime(2024, 5, 3, 12, 0, 0),
                Media = new Media
                {
                    Type = MediaType.Poll,
                    Poll = new Poll { Question = "Tonight?", TotalVoters = 6, Options = [new PollOption { Text = "Yes", Voters = 6 }] },
                },
            },
        ];
        var source = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var slice = PeriodSliceService.BuildPeriodSlice(source, YearBounds(2024), StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        slice!.ParticipantsStatistics.Should().HaveCount(3);
        slice.Polls.Participants.Should().Be(6);
        slice.Polls.Polls.Should().ContainSingle().Which.Turnout.Should().Be(1);
    }

    [Fact]
    public void BuildPeriodSlice_KeepsTheHistoryParticipantOrder_WhenTheOtherParticipantWritesFirst()
    {
        // Arrange
        var users = new List<User> { new() { Id = "anna", FirstName = "Anna" }, new() { Id = "boris", FirstName = "Boris" } };
        var messages = new List<Message>
        {
            Msg("m1", "anna", new DateTime(2024, 5, 1, 9, 0, 0)),
            Msg("m2", "boris", new DateTime(2024, 5, 1, 9, 5, 0)),
            Msg("m3", "boris", new DateTime(2025, 2, 1, 9, 0, 0)),
            Msg("m4", "anna", new DateTime(2025, 2, 1, 9, 5, 0)),
        };
        var source = Analyses.PrivateChat("p", "Private", messages, users);

        // Act
        var slice = PeriodSliceService.BuildPeriodSlice(source, YearBounds(2025), StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        slice!.Users.Select(user => user.Id).Should().Equal("anna", "boris");
    }

    [Fact]
    public void BuildPeriodSlice_SpansAWholeYear_InsideTheHistory()
    {
        // Arrange
        var source = Analyses.Private();

        // Act
        var slice = PeriodSliceService.BuildPeriodSlice(source, YearBounds(2022), StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        AggregateDates(slice!).CommunicationDuration.Should().Be(365);
        slice!.Highlights.CommunicationDays.Should().Be(365);
    }

    [Fact]
    public void BuildPeriodSlice_SpansTheEdgeYears_OnlyAsFarAsTheHistoryReaches()
    {
        // Arrange
        var source = Analyses.Private();
        var history = AggregateDates(source);

        // Act
        var firstYear = PeriodSliceService.BuildPeriodSlice(source, YearBounds(2021), StatisticsSettings.Default, TestContext.Current.CancellationToken);
        var lastYear = PeriodSliceService.BuildPeriodSlice(source, YearBounds(2023), StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        AggregateDates(firstYear!).CommunicationDuration
            .Should().Be((new DateTime(2021, 12, 31) - DayBoundary.Default.DayOf(history.FirstMessageDate)).Days + 1);
        AggregateDates(lastYear!).CommunicationDuration
            .Should().Be((DayBoundary.Default.DayOf(history.LastMessageDate) - new DateTime(2023, 1, 1)).Days + 1);
    }

    [Fact]
    public void BuildPeriodSlice_PastTheDayBoundary_KeepsNewYearsNightWithTheOldYear()
    {
        // Arrange
        var source = BuildAroundNewYear();
        var settings = StatisticsSettings.Default with { DayStartHour = 4 };

        // Act
        var slice = PeriodSliceService.BuildPeriodSlice(source, YearBounds(2025), settings, TestContext.Current.CancellationToken);

        // Assert
        slice!.Messages.Select(message => message.MessageId).Should().BeEquivalentTo("m2", "m3", "m4");
        AggregateDates(slice).CommunicationDuration.Should().Be(365);
    }

    [Fact]
    public void BuildPeriodSlice_AtMidnight_KeepsTheCalendarYear()
    {
        // Arrange
        var source = BuildAroundNewYear();
        var settings = StatisticsSettings.Default with { DayStartHour = 0 };

        // Act
        var slice = PeriodSliceService.BuildPeriodSlice(source, YearBounds(2025), settings, TestContext.Current.CancellationToken);

        // Assert
        slice!.Messages.Select(message => message.MessageId).Should().BeEquivalentTo("m1", "m2", "m3");
    }

    [Fact]
    public async Task GetSliceAsync_ForAllTime_ReturnsTheSourceItself()
    {
        // Arrange
        var source = Analyses.Private();
        var service = new PeriodSliceService();

        // Act
        var slice = await service.GetSliceAsync(source, AnalysisPeriod.AllTime, Today, StatisticsSettings.Default, CancellationToken.None);

        // Assert
        slice.Should().BeSameAs(source);
    }

    [Fact]
    public async Task GetSliceAsync_ForAPeriodWithoutMessages_ReturnsNull()
    {
        // Arrange
        var source = Analyses.Private();
        var service = new PeriodSliceService();

        // Act
        var slice = await service.GetSliceAsync(source, AnalysisPeriod.LastTwelveMonths, Today, StatisticsSettings.Default, CancellationToken.None);

        // Assert
        slice.Should().BeNull();
    }

    [Fact]
    public async Task GetSliceAsync_RepeatedForTheSamePeriod_ReturnsTheCachedSlice()
    {
        // Arrange
        var source = Analyses.Private();
        var service = new PeriodSliceService();
        var first = await service.GetSliceAsync(source, AnalysisPeriod.OfYear(2022), Today, StatisticsSettings.Default, CancellationToken.None);

        // Act
        var repeated = await service.GetSliceAsync(source, AnalysisPeriod.Parse("2022"), Today, StatisticsSettings.Default, CancellationToken.None);

        // Assert
        first.Should().NotBeNull();
        repeated.Should().BeSameAs(first);
    }

    [Fact]
    public async Task GetSliceAsync_KeysOnSettings_SoAChangeRecomputesInsteadOfServingAStaleSlice()
    {
        // Arrange
        var source = Analyses.Private();
        var service = new PeriodSliceService();
        var other = StatisticsSettings.Default with { SessionPauseMinutes = 999 };
        var first = await service.GetSliceAsync(source, AnalysisPeriod.OfYear(2022), Today, StatisticsSettings.Default, CancellationToken.None);

        // Act
        var reconfigured = await service.GetSliceAsync(source, AnalysisPeriod.OfYear(2022), Today, other, CancellationToken.None);

        // Assert
        reconfigured.Should().NotBeSameAs(first);
        reconfigured!.Configuration.SessionPauseThreshold.Should().Be(TimeSpan.FromMinutes(999));
    }

    [Fact]
    public async Task GetSliceAsync_KeysOnTheSource_SoAReloadedDialogIsNotServedItsOldSlice()
    {
        // Arrange
        var source = Analyses.Private();
        var reloaded = Analyses.Private();
        var service = new PeriodSliceService();
        var first = await service.GetSliceAsync(source, AnalysisPeriod.OfYear(2022), Today, StatisticsSettings.Default, CancellationToken.None);

        // Act
        var fromReload = await service.GetSliceAsync(reloaded, AnalysisPeriod.OfYear(2022), Today, StatisticsSettings.Default, CancellationToken.None);

        // Assert
        fromReload.Should().NotBeSameAs(first);
    }

    [Fact]
    public async Task GetSliceAsync_WithAnAlreadyCancelledToken_Throws()
    {
        // Arrange
        var source = Analyses.Private();
        var service = new PeriodSliceService();
        using var cts = new CancellationTokenSource();

        // Act
        await cts.CancelAsync();

        // Assert
        await FluentActions
            .Awaiting(() => service.GetSliceAsync(source, AnalysisPeriod.OfYear(2022), Today, StatisticsSettings.Default, cts.Token))
            .Should().ThrowAsync<OperationCanceledException>();
    }

    private static PeriodBounds YearBounds(int year) => AnalysisPeriod.OfYear(year).Bounds(Today)!.Value;

    private static int YearOfDay(Message message) => StatisticsSettings.Default.DayBoundary.DayOf(message.Date).Year;

    // New Year's nights on either side of 2025, plus a message on each of its edge days.
    private static DialogAnalysisResult BuildAroundNewYear()
    {
        var users = new List<User> { new() { Id = "anna", FirstName = "Anna" }, new() { Id = "boris", FirstName = "Boris" } };
        var messages = new List<Message>
        {
            Msg("m0", "anna", new DateTime(2024, 12, 31, 21, 0, 0)),
            Msg("m1", "boris", new DateTime(2025, 1, 1, 2, 0, 0)),
            Msg("m2", "anna", new DateTime(2025, 1, 1, 12, 0, 0)),
            Msg("m3", "boris", new DateTime(2025, 12, 31, 22, 0, 0)),
            Msg("m4", "anna", new DateTime(2026, 1, 1, 2, 0, 0)),
            Msg("m5", "boris", new DateTime(2026, 1, 1, 12, 0, 0)),
        };
        return Analyses.PrivateChat("p", "Private", messages, users);
    }

    // Anna and Boris write in 2023 and 2025; the roster dates the others' joins, Eve's in the night after 2023 ends.
    private static DialogAnalysisResult GroupWithRosterJoins()
    {
        var users = new List<User> { new() { Id = "anna", FirstName = "Anna" }, new() { Id = "boris", FirstName = "Boris" } };
        var messages = new List<Message>
        {
            Msg("m1", "anna", new DateTime(2023, 3, 1, 12, 0, 0)),
            Msg("m2", "boris", new DateTime(2023, 3, 1, 12, 5, 0)),
            Msg("m3", "anna", new DateTime(2025, 9, 1, 12, 0, 0)),
            Msg("m4", "boris", new DateTime(2025, 9, 1, 12, 5, 0)),
        };
        List<ChatMember> roster =
        [
            new("anna", new DateTime(2022, 1, 1, 12, 0, 0), null, ChatMemberRank.Member),
            new("boris", null, null, ChatMemberRank.Creator),
            new("dan", new DateTime(2023, 5, 10, 12, 0, 0), null, ChatMemberRank.Member),
            new("eve", new DateTime(2024, 1, 1, 2, 0, 0), null, ChatMemberRank.Member),
            new("cleo", new DateTime(2025, 6, 1, 12, 0, 0), null, ChatMemberRank.Member),
        ];
        return new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group, roster);
    }

    private static DateStatistics AggregateDates(DialogAnalysisResult result) =>
        result.UsersStatistics.Single(stats => stats.User is null).DateStatistics;

    private static Message Msg(string id, string fromId, DateTime date) =>
        TestMessages.Text(id, fromId, date, "hello there");
}
