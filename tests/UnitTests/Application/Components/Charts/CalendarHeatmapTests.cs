using AwesomeAssertions;

using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class CalendarHeatmapTests
{
    [Fact]
    public void WritesACalendarAndAHeatmapPerYear()
    {
        // Act
        var json = Write(new CalendarProbe().Options);

        // Assert
        json.GetProperty("calendar").GetArrayLength().Should().Be(1);
        json.GetProperty("series")[0].GetProperty("type").GetString().Should().Be("heatmap");
        json.GetProperty("title")[0].GetProperty("textStyle").GetProperty("fontWeight").GetInt32().Should().Be(600);
    }

    [Fact]
    public void KeepsItsOptionsForTheSameMessages_AndRebuildsThemForOthers()
    {
        // Arrange
        var probe = new CalendarProbe();
        var drawn = probe.Options;

        // Act
        probe.Show(probe.Messages);
        var repassed = probe.Options;
        probe.Show([]);

        // Assert
        repassed.Should().BeSameAs(drawn);
        probe.Options.Should().BeNull();
    }

    [Fact]
    public void DrawsEveryYearToItsLastDay_TheOneStillRunningToo()
    {
        // Act
        var json = Write(new CalendarProbe(
            TestMessages.Text("1", "u1", new DateTime(2023, 5, 2, 12, 0, 0)), TestMessages.Text("2", "u1", new DateTime(2024, 1, 6, 12, 0, 0))).Options);

        // Assert
        json.GetProperty("calendar").EnumerateArray()
            .Select(calendar => string.Join(" – ", calendar.GetProperty("range").EnumerateArray().Select(day => day.GetString())))
            .Should().Equal("2023-01-01 – 2023-12-31", "2024-01-01 – 2024-12-31");
        json.GetProperty("series")[1].GetProperty("data").GetArrayLength().Should().Be(1, "a day to come is an empty cell");
    }

    [Fact]
    public void CountsTheMessagesWritten_NotTheLinesOfTheService()
    {
        // Arrange
        var day = new DateTime(2024, 5, 2, 12, 0, 0);

        // Act
        var json = Write(new CalendarProbe(
            TestMessages.Service("1", day), TestMessages.Text("2", "u1", day), TestMessages.Service("3", day), TestMessages.Text("4", "u2", day),
            TestMessages.Service("5", day), TestMessages.Service("6", day.AddDays(1))).Options);

        // Assert
        var cell = json.GetProperty("series")[0].GetProperty("data").EnumerateArray().Should().ContainSingle("a day of service lines alone is empty").Subject;
        cell[0].GetString().Should().Be("2024-05-02");
        cell[1].GetInt32().Should().Be(2);
    }

    private sealed class CalendarProbe : CalendarHeatmapComponent
    {
        public CalendarProbe(params Message[] messages)
        {
            Messages = messages is [] ? [.. ThreeMemberChat.Messages] : messages;
            DayBoundary = DayBoundary.Default;
            OnParametersSet();
        }

        public void Show(IReadOnlyCollection<Message> messages)
        {
            Messages = messages;
            OnParametersSet();
        }

        public new ChartOptions? Options => base.Options;
    }
}
