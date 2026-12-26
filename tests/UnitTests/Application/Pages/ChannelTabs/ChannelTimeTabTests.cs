using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Pages.ChannelTabs;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Channel;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.ChannelPosts;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.ChannelTabs;

public class ChannelTimeTabTests
{
    private static readonly DateTime FirstMonday = new(2024, 1, 1);

    [Fact]
    public void AverageViews_AreLowVolume_InTheHoursAndWeekdaysWithFewerThanTenPosts()
    {
        // Arrange — 12 Monday posts at 10:00, 3 Tuesday posts at 02:00.
        var tab = TimeProbe.Of(Channel([.. Weekly(FirstMonday, hour: 10, count: 12), .. Weekly(FirstMonday.AddDays(1), hour: 2, count: 3)]));

        // Act
        var hours = tab.Hours;
        var weekdays = tab.Weekdays;

        // Assert
        hours[10].IsLowVolume.Should().BeFalse();
        hours[2].IsLowVolume.Should().BeTrue();
        weekdays.Single(day => day.Label == "Monday").IsLowVolume.Should().BeFalse();
        weekdays.Single(day => day.Label == "Tuesday").IsLowVolume.Should().BeTrue();
        tab.ShowsLowVolumeNote.Should().BeTrue();
    }

    [Fact]
    public void AverageViews_OfOneAlbum_AreLowVolume_HoweverManyPhotosItHas()
    {
        // Arrange
        var tab = TimeProbe.Of(Channel([.. TenPhotoAlbum(FirstMonday.AddHours(10))]));

        // Act
        var hour = tab.Hours[10];

        // Assert
        hour.PostCount.Should().Be(10);
        hour.MeanViews.Should().Be(100_000);
        hour.IsLowVolume.Should().BeTrue();
    }

    [Fact]
    public void AverageViews_BreakTheLine_WhereNothingWasPosted()
    {
        // Arrange
        var tab = TimeProbe.Of(Channel([.. Weekly(FirstMonday, hour: 10, count: 12)]));

        // Act
        var emptyHour = tab.Hours[3];
        var emptyDay = tab.Weekdays.Single(day => day.Label == "Sunday");

        // Assert
        emptyHour.Should().Be(new ChannelTimeTabComponent.PostTimingPoint("03", PostCount: 0, AveragedPostCount: 0, MeanViews: null));
        emptyHour.IsLowVolume.Should().BeFalse("there is no average to doubt");
        emptyDay.MeanViews.Should().BeNull();
    }

    [Fact]
    public void AverageViews_BreakTheLine_WherePostsCarryNoViewCount()
    {
        // Arrange
        var tab = TimeProbe.Of(Channel([Post("a", FirstMonday.AddHours(10), text: "post", views: null)]));

        // Act
        var hour = tab.Hours[10];

        // Assert
        hour.PostCount.Should().Be(1);
        hour.MeanViews.Should().BeNull();
    }

    [Fact]
    public void LowVolumeAverages_AreDrawnAsRings_OnTheLineOfViews()
    {
        // Arrange — hour 10 is well covered, hours 2 and 5 are thin, the rest are empty.
        var tab = TimeProbe.Of(Channel([
            .. Weekly(FirstMonday, hour: 10, count: 12), .. Weekly(FirstMonday, hour: 2, count: 3), .. Weekly(FirstMonday, hour: 5, count: 1)]));

        // Act
        var rings = tab.HourOptions.Markers.Discrete;

        // Assert
        rings.Select(ring => ring.DataPointIndex).Should().Equal(2, 5);
        rings.Should().OnlyContain(ring =>
            ring.SeriesIndex == 1 && ring.FillColor == ChartNeutrals.Background && ring.StrokeColor == PostTimingPalette.MeanViews);
    }

    [Fact]
    public void PostsAndViews_ShareOneChart_WithAnAxisEach()
    {
        // Arrange
        var tab = TimeProbe.Of(Channel([.. Weekly(FirstMonday, hour: 10, count: 12)]));

        // Act
        var options = tab.WeekdayOptions;

        // Assert
        options.Colors.Should().Equal(PostTimingPalette.Posts, PostTimingPalette.MeanViews);
        options.Yaxis.Select(axis => axis.Title.Text.Single()).Should().Equal("Posts", "Average views");
        options.Xaxis.Title.Text.Should().Equal(["Weekday"]);
        options.Yaxis[1].Min.Should().Be(0, "the bars beside the line start from zero too");
        options.Tooltip.Shared.Should().BeTrue();
        tab.Weekdays.Select(day => day.Label).Should().StartWith("Monday").And.EndWith("Sunday");
    }

    [Fact]
    public void AverageViews_AreRoundedToWholeViews()
    {
        // Arrange
        var tab = TimeProbe.Of(Channel([
            Post("a", FirstMonday.AddHours(10), text: "post", views: 1_000),
            Post("b", FirstMonday.AddDays(7).AddHours(10), text: "post", views: 1_001)]));

        // Act
        var hour = tab.Hours[10];
        var monday = tab.Weekdays.Single(day => day.Label == "Monday");

        // Assert
        hour.MeanViews.Should().Be(1_001);
        monday.MeanViews.Should().Be(1_001);
    }

    [Fact]
    public void LowVolumeNote_IsHidden_WhenEveryHourAndWeekdayHasTenPosts()
    {
        // Arrange
        var posts = Enumerable.Range(0, 24)
            .SelectMany(hour => Weekly(
                FirstMonday.AddDays(hour % 7), hour, count: 10,
                idPrefix: string.Create(CultureInfo.InvariantCulture, $"h{hour}-")))
            .ToList();

        // Act
        var tab = TimeProbe.Of(Channel(posts));

        // Assert
        tab.Hours.Should().OnlyContain(hour => !hour.IsLowVolume);
        tab.HourOptions.Markers.Discrete.Should().BeEmpty();
        tab.ShowsLowVolumeNote.Should().BeFalse();
    }

    [Theory]
    [InlineData(ProviderData.PostCounters,
        "Bars: the posts published in each hour and on each weekday. Line: the average views of those posts. "
        + "Correlation, not causation: views keep adding up for days, so the hour a post went out is associated with reach without causing it. "
        + "Rings: hours and weekdays with fewer than 10 posts, an album counted once — an average there rests on a handful of posts.")]
    [InlineData(ProviderData.None, "The posts published in each hour and on each weekday.")]
    public void PostingScheduleNote_SeparatesItsSentencesWithASpace(ProviderData data, string expected)
    {
        // Arrange
        var tab = TimeProbe.Of(Channel([.. Weekly(FirstMonday, hour: 10, count: 12), .. Weekly(FirstMonday.AddDays(1), hour: 2, count: 3)]), data);

        // Act
        var note = tab.Note;

        // Assert
        note.Should().Be(expected);
    }

    [Fact]
    public void Charts_AreRebuilt_OnlyForANewAnalysis()
    {
        // Arrange
        var tab = TimeProbe.Of(Channel([.. Weekly(FirstMonday, hour: 10, count: 12)]));
        var hours = tab.Hours;
        var options = tab.HourOptions;

        // Act & Assert
        tab.Hours.Should().BeSameAs(hours);
        tab.HourOptions.Should().BeSameAs(options);

        tab.Show(Channel([.. Weekly(FirstMonday, hour: 11, count: 12)]));
        tab.Hours.Should().NotBeSameAs(hours);
        tab.Hours[11].PostCount.Should().Be(12);
    }

    private static IEnumerable<Message> Weekly(DateTime firstDay, int hour, int count, string idPrefix = "") =>
        Enumerable.Range(0, count).Select(week =>
            Post(string.Create(CultureInfo.InvariantCulture, $"{idPrefix}{firstDay:MMdd}-{hour}-{week}"),
                firstDay.AddDays(7 * week).AddHours(hour), text: "post", views: 1_000));

    private static ChannelAnalysisResult Channel(IReadOnlyList<Message> posts) => new("chan1", "Dev News", posts, new StatisticsConfiguration());

    private sealed class TimeProbe : ChannelTimeTabComponent
    {
        public static TimeProbe Of(ChannelAnalysisResult statistics, ProviderData? data = null) =>
            new()
            {
                Statistics = statistics.ToldOnly(data ?? ProviderSets.AllData),
                AppState = ProviderAppState.Telling(data ?? ProviderSets.AllData),
            };

        public void Show(ChannelAnalysisResult statistics)
        {
            Statistics = statistics;
            OnParametersSet();
        }

        public IReadOnlyList<PostTimingPoint> Hours => ByHour;

        public IReadOnlyList<PostTimingPoint> Weekdays => ByWeekday;

        public bool ShowsLowVolumeNote => HasLowVolumePoints;

        public string Note => PostingScheduleNote;

        public ApexCharts.ApexChartOptions<PostTimingPoint> HourOptions => ByHourOptions;

        public ApexCharts.ApexChartOptions<PostTimingPoint> WeekdayOptions => ByWeekdayOptions;
    }
}
