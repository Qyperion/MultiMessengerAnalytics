using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Services.Statistics;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services.Statistics;

public class PairSliceServiceTests
{
    [Fact]
    public void BuildPairSlice_KeepsOnlyPairAuthoredMessages_AsAPrivateDialog()
    {
        // Arrange
        var source = Analyses.Group(8, serviceMessages: true, mentions: true);
        var (idA, idB) = TwoBusiest(source);

        // Act
        var slice = PairSliceService.BuildPairSlice(source, idA, idB, StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        slice.Should().NotBeNull();
        slice!.DialogKind.Should().Be(DialogKind.Private);
        slice.Messages.Should().OnlyContain(message => message.FromId == idA || message.FromId == idB);
        slice.Users.Select(user => user.Id).Should().BeEquivalentTo([idA, idB]);

        var expected = source.Messages.Count(message => message.FromId == idA || message.FromId == idB);
        slice.Messages.Should().HaveCount(expected);
    }

    [Fact]
    public void BuildPairSlice_CountsItsPollsVoters_AgainstTheWholeChat()
    {
        // Arrange
        var (messages, users) = GroupConversation.Build(5);
        var source = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var pair = PairSliceService.BuildPairSlice(source, users[0].Id, users[1].Id, StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        pair!.Polls.Participants.Should().Be(source.Polls.Participants).And.BeGreaterThan(2);
    }

    [Fact]
    public void BuildPairSlice_KnowsWhatItsSourceKnows()
    {
        // Arrange
        var source = Analyses.Group(6).ToldOnly(ProviderData.ReplyLinks | ProviderData.MemberEvents);
        var (idA, idB) = TwoBusiest(source);

        // Act
        var slice = PairSliceService.BuildPairSlice(source, idA, idB, StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        slice!.Configuration.KnownData.Should().Be(SourceData.ReplyLinks | SourceData.MemberEvents);
        slice.Tells(SourceData.CallKinds).Should().BeFalse();
    }

    [Fact]
    public void BuildPairSlice_CountsTheRepliesTheTwoSentEachOther_AsTheGroupsReplyPairsDo()
    {
        // Arrange
        var source = Analyses.Group(8, mentions: true);
        var (idA, idB) = TwoBusiest(source);

        // Act
        var slice = PairSliceService.BuildPairSlice(source, idA, idB, StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        var betweenThem = source.InteractionNetwork.ReplyEdges
            .Where(edge => (edge.FromUserId == idA && edge.ToUserId == idB) || (edge.FromUserId == idB && edge.ToUserId == idA))
            .Sum(edge => edge.Count);
        var anyReplies = source.Messages.Count(message =>
            (message.FromId == idA || message.FromId == idB) && !string.IsNullOrEmpty(message.ReplyToMessageId));
        anyReplies.Should().BeGreaterThan(betweenThem, "the two also reply to the rest of the group");
        slice!.WholeDialogStatistics.ReplyStatistics!.TotalReplies.Should().Be(betweenThem);
    }

    [Fact]
    public void BuildPairSlice_KeepsTheTwoInTheSourcesOrder_WhoeverWroteFirstOrMostInThePeriod()
    {
        // Arrange — Bob writes first and most in 2023, Ann in 2024.
        var start = new DateTime(2023, 3, 6, 9, 0, 0);
        Message[] messages =
        [
            TestMessages.Text("1", "bob", start),
            TestMessages.Text("2", "bob", start.AddHours(1)),
            TestMessages.Text("3", "ann", start.AddHours(2)),
            TestMessages.Text("4", "ann", start.AddYears(1)),
            TestMessages.Text("5", "ann", start.AddYears(1).AddHours(1)),
            TestMessages.Text("6", "bob", start.AddYears(1).AddHours(2)),
        ];
        User[] users = [new() { Id = "ann", FirstName = "Ann" }, new() { Id = "bob", FirstName = "Bob" }];
        var history = new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);

        // Act
        var orders = new[] { 2023, 2024 }.Select(year =>
        {
            var bounds = new PeriodBounds(new DateTime(year, 1, 1), new DateTime(year + 1, 1, 1));
            var period = PeriodSliceService.BuildPeriodSlice(history, bounds, StatisticsSettings.Default, TestContext.Current.CancellationToken)!;
            var pair = PairSliceService.BuildPairSlice(period, "ann", "bob", StatisticsSettings.Default, TestContext.Current.CancellationToken)!;
            return pair.ParticipantsStatistics.Select(member => member.MemberId);
        }).ToList();

        // Assert
        orders[0].Should().Equal(history.Users.Select(user => user.Id));
        orders[1].Should().Equal(orders[0]);
    }

    [Fact]
    public void BuildPairSlice_ForAPairThatNeverWrote_ReturnsNull()
    {
        // Arrange
        var source = Analyses.Group(6, serviceMessages: true, mentions: true);

        // Act
        var slice = PairSliceService.BuildPairSlice(source, "ghost-1", "ghost-2", StatisticsSettings.Default, TestContext.Current.CancellationToken);

        // Assert
        slice.Should().BeNull();
    }

    [Fact]
    public async Task GetPairSliceAsync_IsSymmetric_SoReversedIdsHitTheCache()
    {
        // Arrange
        var source = Analyses.Group(8, serviceMessages: true, mentions: true);
        var (idA, idB) = TwoBusiest(source);
        var service = new PairSliceService();

        var forward = await service.GetPairSliceAsync(source, idA, idB, StatisticsSettings.Default, CancellationToken.None);

        // Act
        var reversed = await service.GetPairSliceAsync(source, idB, idA, StatisticsSettings.Default, CancellationToken.None);

        // Assert
        reversed.Should().BeSameAs(forward);
    }

    [Fact]
    public async Task GetPairSliceAsync_KeysOnSettings_SoAChangeRecomputesInsteadOfServingAStaleSlice()
    {
        // Arrange
        var source = Analyses.Group(8, serviceMessages: true, mentions: true);
        var (idA, idB) = TwoBusiest(source);
        var service = new PairSliceService();
        var other = StatisticsSettings.Default with { SessionPauseMinutes = 999 };

        var first = await service.GetPairSliceAsync(source, idA, idB, StatisticsSettings.Default, CancellationToken.None);
        var repeated = await service.GetPairSliceAsync(source, idA, idB, StatisticsSettings.Default, CancellationToken.None);

        // Act
        var reconfigured = await service.GetPairSliceAsync(source, idA, idB, other, CancellationToken.None);

        // Assert
        repeated.Should().BeSameAs(first);
        reconfigured.Should().NotBeSameAs(first);
    }

    [Fact]
    public async Task GetPairSliceAsync_KeysOnTheSource_SoAPeriodSliceOfTheSameDialogGetsItsOwnPair()
    {
        // Arrange
        var source = Analyses.Group(8, serviceMessages: true, mentions: true);
        var (idA, idB) = TwoBusiest(source);
        var firstDay = source.Messages.Min(message => message.Date).Date;
        var lastDay = source.Messages.Max(message => message.Date).Date;
        var periodSlice = PeriodSliceService.BuildPeriodSlice(
            source, new PeriodBounds(firstDay, lastDay), StatisticsSettings.Default, TestContext.Current.CancellationToken)!;
        var service = new PairSliceService();
        var fromHistory = await service.GetPairSliceAsync(source, idA, idB, StatisticsSettings.Default, CancellationToken.None);

        // Act
        var fromPeriod = await service.GetPairSliceAsync(periodSlice, idA, idB, StatisticsSettings.Default, CancellationToken.None);

        // Assert
        periodSlice.TargetDialogId.Should().Be(source.TargetDialogId);
        fromPeriod.Should().NotBeSameAs(fromHistory);
        fromPeriod!.Messages.Should().OnlyContain(message => StatisticsSettings.Default.DayBoundary.DayOf(message.Date) < lastDay);
    }

    [Fact]
    public async Task GetPairSliceAsync_WithAnAlreadyCancelledToken_Throws()
    {
        // Arrange
        var source = Analyses.Group(8, serviceMessages: true, mentions: true);
        var (idA, idB) = TwoBusiest(source);
        var service = new PairSliceService();
        using var cts = new CancellationTokenSource();

        // Act
        await cts.CancelAsync();

        // Assert
        await FluentActions
            .Awaiting(() => service.GetPairSliceAsync(source, idA, idB, StatisticsSettings.Default, cts.Token))
            .Should().ThrowAsync<OperationCanceledException>();
    }

    private static (string IdA, string IdB) TwoBusiest(DialogAnalysisResult source)
    {
        var busiest = source.UsersStatistics
            .Where(user => user.User != null)
            .OrderByDescending(user => user.CountStatistics.MessagesCount)
            .Take(2)
            .Select(user => user.MemberId)
            .ToList();
        return (busiest[0], busiest[1]);
    }
}
