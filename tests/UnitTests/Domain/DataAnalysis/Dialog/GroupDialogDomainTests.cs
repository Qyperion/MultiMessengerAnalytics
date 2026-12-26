using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Collections.Concurrent;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Dialog;

public sealed class GroupDialogDomainTests
{
    private static readonly ConcurrentDictionary<int, (IReadOnlyList<Message> Messages, DialogAnalysisResult Stats)> Cache = new();

    private static (IReadOnlyList<Message> Messages, DialogAnalysisResult Stats) Build(int userCount) =>
        Cache.GetOrAdd(userCount, n =>
        {
            var (messages, users) = GroupConversation.Build(n);
            var stats = new DialogAnalysisResult(
                targetDialogId: $"group-{n}",
                targetDialogName: $"Group of {n}",
                messages: messages,
                users: users,
                configuration: new StatisticsConfiguration(),
                dialogKind: DialogKind.Group);
            return (messages, stats);
        });

    public static TheoryData<int> UserCounts => [5, 10, 20, 30, 50];

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void Build_GroupConversation_ProducesExpectedShape(int n)
    {
        // Arrange & Act
        var (messages, stats) = Build(n);

        // Assert
        stats.DialogKind.Should().Be(DialogKind.Group);
        messages.Should().NotBeEmpty();
        stats.UsersStatistics.Should().HaveCount(n + 1);
        stats.UsersStatistics[0].User.Should().BeNull();
        stats.WholeDialogStatistics.Should().BeSameAs(stats.UsersStatistics[0]);
        stats.ParticipantsStatistics.Should().Equal(stats.UsersStatistics.Skip(1));
        stats.Users.Should().HaveCount(n);
        stats.Users.Select(u => u.Id).Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void Aggregate_CountsWhatTheMembersWrote_LeavingServiceMessagesOut(int n)
    {
        // Arrange
        var (messages, stats) = Build(n);

        // Act
        int serviceMessages = messages.Count(m => string.IsNullOrEmpty(m.FromId));

        // Assert
        serviceMessages.Should().BeGreaterThan(0, "the fixture plants service messages to exercise the empty-FromId path");

        stats.UsersStatistics[0].CountStatistics.MessagesCount.Should().Be(messages.Count - serviceMessages);
        stats.UsersStatistics.Skip(1).Sum(s => s.CountStatistics.MessagesCount).Should().Be(messages.Count - serviceMessages);
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void MessageShares_LeaveServiceMessagesOut_AndAddUpToOne(int n)
    {
        // Arrange
        var (messages, stats) = Build(n);
        var members = stats.UsersStatistics.Skip(1).ToList();

        // Act
        var shares = members.ToDictionary(member => member.MemberId, stats.MessageShareOf);

        // Assert
        stats.AuthoredMessagesCount.Should().Be(messages.Count(message => !string.IsNullOrEmpty(message.FromId)));
        shares.Values.Sum().Should().BeApproximately(1, 1e-9);
        shares.Should().AllSatisfy(share => share.Value.Should().BeApproximately(
            stats.Reciprocity.OverallSharePercentByUserId[share.Key] / 100, 1e-9,
            "the Balance tab shows the same share as every other tab"));
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void YearOverYearAndDayStarters_LeaveServiceMessagesOut(int n)
    {
        // Arrange
        var (messages, stats) = Build(n);
        var authored = messages.Where(message => !string.IsNullOrEmpty(message.FromId)).ToList();
        var dayBoundary = stats.Configuration.DayBoundary;

        // Act
        int yearOverYearTotal = stats.YearOverYear.ByYear.Sum(year => year.TotalForYear);
        int authoredDays = authored.Select(message => dayBoundary.DayOf(message.Date)).Distinct().Count();

        // Assert
        yearOverYearTotal.Should().Be(authored.Count);
        stats.DailyOpenerStatistics.TotalDays.Should().Be(authoredDays);
        stats.DailyOpenerStatistics.UsersResults.Sum(result => result.DaysOpened).Should().Be(authoredDays);
        stats.DailyOpenerStatistics.UsersResults.Sum(result => result.DaysClosed).Should().Be(authoredDays);
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void Reciprocity_BalanceAndShares_AreValidForNUsers(int n)
    {
        // Arrange
        var (_, stats) = Build(n);

        // Act
        var reciprocity = stats.Reciprocity;

        // Assert
        reciprocity.OverallBalanceScore.Should().BeInRange(0, 1);
        reciprocity.OverallSharePercentByUserId.Should().HaveCount(n);
        reciprocity.OverallSharePercentByUserId.Values.Sum().Should().BeApproximately(100, 0.001);

        var months = stats.TrendStatistics.Balance[TrendPeriodGrouping.Month].Where(month => month.TotalMessages > 0).ToList();
        months.Should().NotBeEmpty();
        months.Should().AllSatisfy(month =>
        {
            month.SharePercentByUserId.Should().HaveCount(n);
            month.SharePercentByUserId.Values.Sum().Should().BeApproximately(100, 0.001);
        });
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void ActivitySynchrony_IsValidForNUsers(int n)
    {
        // Arrange
        var (_, stats) = Build(n);

        // Act
        var sync = stats.ActivitySynchrony;

        // Assert
        sync.ByHour.Should().HaveCount(24);
        sync.OverallSyncScore.Should().BeInRange(0, 1);
        sync.MeanPairwiseSyncScore.Should().BeInRange(0, 1);
        sync.ByHour.Should().AllSatisfy(h => h.OverlapScore.Should().BeInRange(0, 1));
        sync.TopActiveHoursByUser.Should().HaveCount(n);
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void CrossUserModules_ExposeOneResultPerParticipant(int n)
    {
        // Arrange & Act
        var (_, stats) = Build(n);

        // Assert
        stats.ConversationFlow.UsersResults.Should().HaveCount(n);
        stats.ConversationFlow.ResultByUserId.Should().HaveCount(n);
        stats.InitiativeStatistics.UsersResults.Should().HaveCount(n);
        stats.MonologueStatistics.UsersResults.Should().HaveCount(n);
        stats.DailyOpenerStatistics.UsersResults.Should().HaveCount(n);
        stats.Questions.UsersResults.Should().HaveCount(n);
        stats.RapidFireMessaging.UsersResults.Should().HaveCount(n);
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void PerUserPercentages_StayWithinValidRanges(int n)
    {
        // Arrange
        var (_, stats) = Build(n);

        // Act
        stats.InitiativeStatistics.UsersResults.Sum(r => r.InitiativesCount)
            .Should().Be(stats.InitiativeStatistics.TotalInitiatives);

        // Assert
        stats.InitiativeStatistics.UsersResults.Should().AllSatisfy(r =>
            r.InitiativesPercentage.Should().BeInRange(0, 100));

        stats.DailyOpenerStatistics.UsersResults.Should().AllSatisfy(r =>
        {
            r.OpenerPercentage.Should().BeInRange(0, 100);
            r.CloserPercentage.Should().BeInRange(0, 100);
        });

        stats.MonologueStatistics.UsersResults.Should().AllSatisfy(r =>
            r.MonologueMessagesPercentage.Should().BeInRange(0, 100));

        stats.RapidFireMessaging.UsersResults.Should().AllSatisfy(r =>
            r.RapidFireMessagesPercentage.Should().BeInRange(0, 100));
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void StylometricFingerprints_AreFiniteForEveryUser(int n)
    {
        // Arrange & Act
        var (_, stats) = Build(n);

        // Assert
        stats.UsersStatistics.Should().AllSatisfy(per =>
        {
            per.StylometricFingerprint.Dimensions.Should().HaveCount(8);
            per.StylometricFingerprint.Dimensions.Should().AllSatisfy(d =>
            {
                if (d.RawValue is not { } raw)
                    return;

                raw.Should().BeGreaterThanOrEqualTo(0);
                double.IsFinite(raw).Should().BeTrue();
            });
        });
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void Trends_BalanceScores_StayWithinUnitInterval(int n)
    {
        // Arrange & Act
        var (_, stats) = Build(n);

        // Assert
        foreach (var grouping in Enum.GetValues<TrendPeriodGrouping>())
        {
            stats.TrendStatistics.Summaries[grouping].Should().NotBeNull();

            foreach (var period in stats.TrendStatistics.Balance[grouping])
            {
                period.SharePercentByUserId.Should().HaveCount(n);
                if (period.TotalMessages > 0)
                {
                    period.BalanceScore.Should().NotBeNull();
                    period.BalanceScore!.Value.Should().BeInRange(0, 1);
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void Sessions_CoverEveryMessageWithAnAuthor_AndExceedOne(int n)
    {
        // Arrange & Act
        var (messages, stats) = Build(n);

        // Assert
        messages.Should().Contain(message => !message.IsAuthored);
        stats.SessionStatistics.Sessions.Sum(s => s.Messages.Count).Should().Be(messages.Count(message => message.IsAuthored));
        stats.SessionStatistics.SessionsCount.Should().BeGreaterThan(1);
    }

    [Theory]
    [MemberData(nameof(UserCounts))]
    public void Highlights_ProduceSensibleMaxima(int n)
    {
        // Arrange
        var (_, stats) = Build(n);

        // Act
        var highlights = stats.Highlights;

        // Assert
        highlights.CommunicationDays.Should().BeGreaterThan(0);
        highlights.BiggestDay!.MessagesCount.Should().BeGreaterThan(0);
        highlights.BusiestHour!.MessagesCount.Should().BeGreaterThan(0);
        highlights.FirstMessage.Should().NotBeNull();
        highlights.LongestSession.Should().NotBeNull();
    }

    [Fact]
    public void Build_IsDeterministic_ForSameUserCount()
    {
        // Arrange
        var (messagesA, usersA) = GroupConversation.Build(12);

        // Act
        var (messagesB, _) = GroupConversation.Build(12);

        // Assert
        messagesB.Count.Should().Be(messagesA.Count);

        var statsA = Analyses.PrivateChat("g", "g", messagesA, usersA);
        var statsB = Analyses.PrivateChat("g", "g", messagesB, usersA);

        statsB.UsersStatistics[0].CountStatistics.WordsCount
            .Should().Be(statsA.UsersStatistics[0].CountStatistics.WordsCount);
        statsB.SessionStatistics.SessionsCount.Should().Be(statsA.SessionStatistics.SessionsCount);
        statsB.Reciprocity.OverallBalanceScore.Should().Be(statsA.Reciprocity.OverallBalanceScore);
    }
}
