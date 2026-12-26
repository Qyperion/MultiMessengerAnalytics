using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Navigation;
using MultiMessengerAnalytics.Application.Pages.StatisticTabs;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.Application.Charting;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.StatisticTabs;

public class SessionStatisticsTabTests
{
    [Fact]
    public void SessionsHint_IsTheGlossaryMeaningAndThePauseOfTheChat()
    {
        // Arrange
        var (messages, users) = CharacterizationDialog.Build();
        var configuration = new StatisticsConfiguration { SessionPauseThreshold = TimeSpan.FromMinutes(45) };

        // Act
        var tab = new SessionsTab(new DialogAnalysisResult("d", "Dialog", messages, users, configuration, DialogKind.Private));

        // Assert
        tab.Hint.Should().StartWith("One conversation, from its first message until a long pause. ")
            .And.Contain("a pause of at least 45 min");
        tab.SettingsHref.Should().Be(AppRoutes.StatisticsSettings);
    }

    [Fact]
    public void Distributions_MarkTheColumnsTheirMediansFallInto()
    {
        // Arrange
        var (messages, users) = CharacterizationDialog.Build();
        var stats = new DialogAnalysisResult("d", "Dialog", messages, users, new StatisticsConfiguration(), DialogKind.Private);
        var sessions = stats.SessionStatistics;

        // Act
        var tab = new SessionsTab(stats);
        tab.Init();

        // Assert
        string lengthColumn = StatisticsConstants.Sessions.LengthBuckets
            .First(bucket => sessions.MedianMessagesPerSession <= bucket.MaxCount).Label;
        int durationIndex = StatisticsConstants.Sessions.DurationBuckets.UpperBounds
            .Count(bound => sessions.MedianSessionDuration.TotalMinutes >= bound);
        string durationColumn = MinuteBucketLabels.Of(sessions.SessionDurationDistribution)[durationIndex];
        tab.LengthMedian.X.Should().Be(lengthColumn);
        tab.LengthMedian.Label.Text.Line().Should().Contain("Median ").And.Contain("message");
        tab.DurationMedian.X.Should().Be(durationColumn);
    }

    [Fact]
    public void LongestSessions_GiveNoPaceToASessionShorterThanAMinute()
    {
        // Arrange
        var start = new DateTime(2024, 3, 1, 10, 0, 0);
        Message At(string id, string from, DateTime date) =>
            new() { MessageId = id, FromId = from, Date = date, Text = "hi" };
        var stats = new DialogAnalysisResult("d", "Dialog",
            [
                At("1", "a", start), At("2", "b", start.AddSeconds(15)),
                At("3", "a", start.AddHours(5)), At("4", "b", start.AddHours(5).AddMinutes(30)),
                At("5", "a", start.AddHours(5).AddMinutes(60)),
            ],
            [new User { Id = "a", FirstName = "A" }, new User { Id = "b", FirstName = "B" }],
            new StatisticsConfiguration { SessionPauseThreshold = TimeSpan.FromMinutes(45) }, DialogKind.Private);

        // Act
        var rows = new SessionsTab(stats).LongestSessions;

        // Assert
        rows.Select(row => (row.MessagesCount, row.MessagesPerHourText))
            .Should().Equal((3, NumberFormat.Average(3)), (2, Placeholder.Missing));
    }

    private sealed class SessionsTab : SessionStatisticsTabComponent
    {
        public SessionsTab(DialogAnalysisResult stats)
        {
            AppState = new ScopedAppState();
            Statistics = stats;
        }

        public void Init() => OnParametersSet();

        public ApexCharts.AnnotationsXAxis LengthMedian => LengthChartOptions.Annotations.Xaxis.Single();

        public ApexCharts.AnnotationsXAxis DurationMedian => DurationChartOptions.Annotations.Xaxis.Single();

        public IReadOnlyList<SessionRowViewModel> LongestSessions => LongestSessionsViewModels;

        public string Hint => SessionHint;
        public string? SettingsHref => SessionSettingsHref;
    }
}
