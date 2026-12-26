using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.Channels;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Channels;

public class ChannelStatsComponentTests
{
    private const string ChannelId = "chan1";

    [Fact]
    public void HeaderFacts_ListHandleSubscribersPostsWindowAndId_AsSeparateParts()
    {
        // Arrange & Act
        var component = BuildComponent(username: "devnews", subscribersCount: 950);

        // Assert
        var parts = component.GetHeaderFacts();
        parts.Should().HaveCount(5);
        parts[0].Should().Be("@devnews");
        parts[1].Should().Be("950 subscribers");
        parts[2].Should().Be("2 posts");
        parts[3].Should().Contain(" – ");
        parts[4].Should().Be($"ID {ChannelId}");
    }

    [Fact]
    public void HeaderFacts_StartWithSubscribers_ForAChannelWithoutAHandle()
    {
        // Arrange & Act
        var component = BuildComponent(username: string.Empty, subscribersCount: 950);

        // Assert
        var parts = component.GetHeaderFacts();
        parts.Should().HaveCount(4);
        parts[0].Should().Be("950 subscribers");
    }

    [Fact]
    public void HeaderFacts_LeaveTheSubscribersOut_WhereTheMessengerDoesNotTellThem()
    {
        // Arrange & Act
        var component = BuildComponent(username: "devnews", subscribersCount: 0);

        // Assert
        component.GetHeaderFacts().Should().HaveCount(4).And.NotContain(fact => fact.Contains("subscriber"));
    }

    [Fact]
    public void HeaderFacts_NameTheDaysOfTheFirstAndLastPost_FromTheDayStart_NotTheClock()
    {
        // Arrange — the last post, at 02:00 on 1 January, still belongs to 31 December.
        var component = BuildComponent(
            username: "devnews",
            subscribersCount: 950,
            [
                Post("p1", new DateTime(2024, 6, 1, 9, 0, 0), text: "first post", views: 500),
                Post("p2", new DateTime(2025, 1, 1, 2, 0, 0), text: "second post", views: 700),
            ]);

        // Act
        var window = component.GetHeaderFacts()[3];

        // Assert
        window.Should().Be($"{Day(2024, 6, 1)} – {Day(2024, 12, 31)}");
    }

    [Fact]
    public void CountersHint_SaysWhatCountsThePostsOutsideTheRefreshKeep()
    {
        // Arrange — both posts were older than the window when the counters were dated.
        var component = BuildComponent(username: "devnews", subscribersCount: 950, countersFetchedAt: new DateTime(2024, 12, 1));

        // Act & Assert
        component.GetCountersHint().Should().Contain("Posts older than 90 days").And.EndWith("keep the counts of their last refresh.");
    }

    private static string Day(int year, int month, int day) =>
        new DateTime(year, month, day).ToString("d", CultureInfo.CurrentCulture);

    private static TestComponent BuildComponent(
        string username, int subscribersCount, IReadOnlyCollection<Message>? posts = null, DateTime countersFetchedAt = default)
    {
        var appState = new ScopedAppState
        {
            Channels = [new DtoChannel { Id = ChannelId, Title = "Dev News", Username = username }],
        };
        var statistics = new ChannelAnalysisResult(
            ChannelId,
            "Dev News",
            posts ??
            [
                Post("p1", new DateTime(2024, 1, 1, 9, 0, 0), text: "first post", views: 500),
                Post("p2", new DateTime(2024, 1, 2, 10, 0, 0), text: "second post", views: 700),
            ], new StatisticsConfiguration(),
            subscribersCount: subscribersCount,
            countersFetchedAt: countersFetchedAt);
        appState.Residency.PublishChannelStatistics(ResidencyKeys.ForChannel(ChannelId), statistics);

        var component = new TestComponent();
        component.SetDependencies(appState, ChannelId);
        return component;
    }

    private sealed class TestComponent : ChannelStatsComponent
    {
        public void SetDependencies(ScopedAppState appState, string channelId)
        {
            AppState = appState;
            ChannelId = channelId;
        }

        public IReadOnlyList<string> GetHeaderFacts() => HeaderFactLabels;

        public string GetCountersHint() => CountersHint;
    }
}
