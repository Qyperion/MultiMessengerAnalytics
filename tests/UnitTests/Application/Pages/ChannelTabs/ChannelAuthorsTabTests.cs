using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Pages.ChannelTabs;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.ChannelTabs;

public class ChannelAuthorsTabTests
{
    private static readonly DateTime Start = new(2024, 1, 1, 9, 0, 0);

    [Fact]
    public void EngagementRateColumn_ExplainsTheRate_AndWhyAnAuthorsDiffersFromTheChannels()
    {
        // Arrange
        var channel = new ChannelAnalysisResult("chan1", "Dev News",
        [
            Post("1", Start, text: "post", views: 1_000, postAuthor: "Ann"),
            Post("2", Start.AddHours(1), text: "post", views: 1_000),
        ], new StatisticsConfiguration());
        var tab = AuthorsProbe.Of(channel);

        // Act
        var breakdown = tab.Breakdown;

        // Assert
        breakdown.ColumnTitles[5].Should().Be("Engagement rate");
        breakdown.ColumnHintAt(5).Should().StartWith("(Reactions + comments + forwards) ÷ views of a post")
            .And.Contain("averaged over posts with at least")
            .And.EndWith("so it can sit above or below the channel's.");
        Enumerable.Range(0, 5).Should().OnlyContain(index => breakdown.ColumnHintAt(index) == null);
    }

    [Fact]
    public void ActiveColumn_NamesTheDaysOfTheFirstAndLastPost_FromTheDayStart_NotTheClock()
    {
        // Arrange — the last post, at 02:00 on 2 January, still belongs to 1 January.
        var channel = new ChannelAnalysisResult("chan1", "Dev News",
        [
            Post("1", Start, text: "post", views: 1_000, postAuthor: "Ann"),
            Post("2", new DateTime(2024, 1, 2, 2, 0, 0), text: "post", views: 1_000, postAuthor: "Ann"),
        ], new StatisticsConfiguration());
        var tab = AuthorsProbe.Of(channel);

        // Act
        var cells = tab.Breakdown.NamedRows.Single(row => row.Name == "Ann").Cells;

        // Assert
        string day = new DateTime(2024, 1, 1).ToString("d", CultureInfo.CurrentCulture);
        cells[^1].Should().Be($"{day} – {day}");
    }

    [Fact]
    public void TopTypeColumn_CallsAPostWithoutTextOrMediaOther_NotService()
    {
        // Arrange
        var channel = new ChannelAnalysisResult("chan1", "Dev News",
        [
            Post("1", Start, views: 1_000, postAuthor: "Ann"),
        ], new StatisticsConfiguration());
        var tab = AuthorsProbe.Of(channel);

        // Act
        var cells = tab.Breakdown.NamedRows.Single(row => row.Name == "Ann").Cells;

        // Assert
        tab.Breakdown.ColumnTitles[6].Should().Be("Top type");
        cells[6].Should().Be("Other");
        tab.Breakdown.TagColumns.Should().Equal(6);
    }

    [Fact]
    public void WithoutPostCounters_TheViewsAreLeftOut_AndEngagementReadsAsReactions()
    {
        // Arrange
        var channel = new ChannelAnalysisResult("chan1", "Dev News",
        [
            Post("1", Start, text: "post", reactions: [React("👍", 3)], postAuthor: "Ann"),
            Post("2", Start.AddHours(1), text: "post"),
        ], new StatisticsConfiguration()).ToldOnly(ProviderSets.AllData & ~ProviderData.PostCounters);

        // Act
        var tab = AuthorsProbe.Of(channel);

        // Assert
        tab.Breakdown.ColumnTitles.Should().Equal("Posts", "Share", "Reactions", "Top type", "Active");
        tab.Breakdown.TagColumns.Should().Equal(3);
        tab.Breakdown.NamedRows.Single(row => row.Name == "Ann").Cells.Should().HaveCount(5).And.HaveElementAt(2, "3");
        tab.ShowsViews.Should().BeFalse();
        tab.Note.Should().Be(MissingDataNotes.For(ProviderData.PostCounters, profile: null));
    }

    [Fact]
    public void WithPostCounters_EveryColumnStays_AndNothingIsSaidAboutThem()
    {
        // Arrange & Act
        var tab = AuthorsProbe.Of(new ChannelAnalysisResult("chan1", "Dev News", [Post("1", Start, text: "post", views: 1_000, postAuthor: "Ann")], new StatisticsConfiguration()));

        // Assert
        tab.Breakdown.ColumnTitles.Should().HaveCount(8).And.Contain(["Views", "Average views", "Engagement", "Engagement rate"]);
        tab.ShowsViews.Should().BeTrue();
        tab.Note.Should().BeNull();
    }

    [Theory]
    [InlineData(GroupPresentationContext.DefaultTopK, false)]
    [InlineData(GroupPresentationContext.DefaultTopK + 2, true)]
    public void IntroDetails_SpeakOfTheOthersRow_OnlyWhenSomeAuthorsAreFolded(int authors, bool folds)
    {
        // Arrange
        var channel = new ChannelAnalysisResult("chan1", "Dev News",
            [.. Enumerable.Range(1, authors).Select(i => Post($"{i}", Start.AddHours(i), text: "post", postAuthor: $"Author {i}"))],
            new StatisticsConfiguration());

        // Act
        var tab = AuthorsProbe.Of(channel);

        // Assert
        tab.Breakdown.HasOthers.Should().Be(folds);
        tab.Details.Contains("folded Others row", StringComparison.Ordinal).Should().Be(folds);
        tab.Details.Should().EndWith(folds ? "on the folded Others row." : "two admins of one name count as one.");
    }

    [Fact]
    public void AnotherAnalysis_BringsItsOwnAuthors()
    {
        // Arrange
        var tab = AuthorsProbe.Of(Channel("Ann"));
        var before = tab.Breakdown;

        // Act
        tab.Show(Channel("Bob"));

        // Assert
        before.NamedRows.Select(row => row.Name).Should().Equal("Ann");
        tab.Breakdown.NamedRows.Select(row => row.Name).Should().Equal("Bob");
    }

    private static ChannelAnalysisResult Channel(string author) =>
        new("chan1", "Dev News", [Post("1", Start, text: "post", postAuthor: author)], new StatisticsConfiguration());

    private sealed class AuthorsProbe : ChannelAuthorsTabComponent
    {
        public static AuthorsProbe Of(ChannelAnalysisResult statistics)
        {
            var probe = new AuthorsProbe { AppState = new ScopedAppState() };
            probe.Show(statistics);
            return probe;
        }

        public void Show(ChannelAnalysisResult statistics)
        {
            Statistics = statistics;
            OnParametersSet();
        }

        public GroupBreakdown Breakdown => AuthorsBreakdown;

        public string Details => IntroDetails;

        public bool ShowsViews => HasPostCounters;

        public string? Note => PostCountersNote;
    }
}
