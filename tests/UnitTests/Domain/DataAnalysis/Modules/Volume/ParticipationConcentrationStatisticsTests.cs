using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Volume;

public sealed class ParticipationConcentrationStatisticsTests
{
    [Fact]
    public void UniformCounts_YieldZeroGini()
    {
        // Arrange & Act
        var stats = new ParticipationConcentrationStatistics(BuildStats(("a", 10), ("b", 10), ("c", 10)));

        // Assert
        stats.Gini.Should().BeApproximately(0.0, 1e-9);
    }

    [Fact]
    public void SingleSenderOfEverything_YieldsNMinusOneOverN()
    {
        // Arrange & Act
        var stats = new ParticipationConcentrationStatistics(BuildStats(("a", 40), ("b", 0), ("c", 0), ("d", 0)));

        // Assert
        stats.Gini.Should().BeApproximately(3.0 / 4.0, 1e-9);
    }

    [Fact]
    public void TwoMembers_SeventyFiveTwentyFive_YieldsQuarter()
    {
        // Arrange & Act
        var stats = new ParticipationConcentrationStatistics(BuildStats(("a", 75), ("b", 25)));

        // Assert
        stats.Gini.Should().BeApproximately(0.25, 1e-9);
    }

    [Fact]
    public void FewerThanTwoMembers_YieldZeroGini()
    {
        // Arrange & Act
        var stats = new ParticipationConcentrationStatistics(BuildStats(("a", 10)));

        // Assert
        stats.Gini.Should().Be(0.0);
    }

    [Fact]
    public void AllSilentRoster_YieldsZeroGini()
    {
        // Arrange & Act
        var stats = new ParticipationConcentrationStatistics(BuildStats(("a", 0), ("b", 0)));

        // Assert
        stats.Gini.Should().Be(0.0);
    }

    [Fact]
    public void AggregateScopeIsIgnored_AndMemberOrderDoesNotMatter()
    {
        // Arrange & Act
        var withAggregate = new ParticipationConcentrationStatistics(BuildStats(includeAggregate: true, ("a", 75), ("b", 25)));
        var reversedNoAggregate = new ParticipationConcentrationStatistics(BuildStats(("b", 25), ("a", 75)));

        // Assert
        withAggregate.Gini.Should().Be(reversedNoAggregate.Gini);
    }

    private static IReadOnlyList<UserMessagesStatistics> BuildStats(params (string Id, int Count)[] members) =>
        BuildStats(includeAggregate: false, members);

    private static IReadOnlyList<UserMessagesStatistics> BuildStats(
        bool includeAggregate, params (string Id, int Count)[] members)
    {
        var users = members.Select(member => new User { Id = member.Id, FirstName = member.Id }).ToList();
        var messages = members
            .SelectMany(member => Enumerable.Range(0, member.Count).Select(index => new Message
            {
                MessageId = $"{member.Id}-{index}",
                FromId = member.Id,
                Date = new DateTime(2025, 1, 1, 9, 0, 0, DateTimeKind.Utc).AddMinutes(index),
                Text = "x",
            }))
            .ToList();
        var context = DialogAnalysisContext.Build(messages, users, new StatisticsConfiguration());

        // A member without messages has no scope in the context; an empty one keeps the zero counts.
        var stats = users
            .Select(user => context.UserScopes.FirstOrDefault(scope => scope.User?.Id == user.Id) ?? new UserScope(user, []))
            .Select(scope => UserMessagesStatistics.FromScope(scope, context))
            .ToList();

        if (includeAggregate)
            stats.Insert(0, UserMessagesStatistics.FromScope(context.AggregateScope, context));

        return stats;
    }
}
