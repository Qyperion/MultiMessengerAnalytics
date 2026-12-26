using AwesomeAssertions;

using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class MemberRaceChartTests
{
    [Fact]
    public void WritesATimelineStepPerPeriod_OverBarsSortedInRealTime()
    {
        // Arrange
        var race = new MemberRace(
            ["Jan 2024", "Feb 2024", "Mar 2024"],
            [new MemberRaceRunner("Ann", "#ff0000", [60, 70, 70]), new MemberRaceRunner("Bob", "#00ff00", [40, 130, 230])],
            EndsWithQuietTail: false);

        // Act
        var json = Write(new RaceProbe(race, reducedMotion: false).Options);

        // Assert
        var baseOption = json.GetProperty("baseOption");
        var timeline = baseOption.GetProperty("timeline")[0];
        timeline.GetProperty("data").EnumerateArray().Select(step => step.GetString()).Should().Equal("Jan 2024", "Feb 2024", "Mar 2024");
        timeline.GetProperty("currentIndex").GetInt32().Should().Be(2, "the chart opens on the totals of the whole history");
        timeline.GetProperty("autoPlay").GetBoolean().Should().BeFalse();
        timeline.GetProperty("loop").GetBoolean().Should().BeFalse();
        baseOption.GetProperty("series")[0].GetProperty("realtimeSort").GetBoolean().Should().BeTrue();
        baseOption.GetProperty("series")[0].GetProperty("colorBy").GetString().Should().Be("data");
        baseOption.GetProperty("color").EnumerateArray().Select(color => color.GetString()).Should().Equal("#ff0000", "#00ff00");
        baseOption.GetProperty("yAxis").GetProperty("data").EnumerateArray().Select(name => name.GetString()).Should().Equal("Ann", "Bob");
        baseOption.GetProperty("animationDurationUpdate").GetDouble().Should().BePositive();
        var valueAxis = baseOption.GetProperty("xAxis");
        valueAxis.GetProperty("max").GetString().Should().Be("dataMax");
        valueAxis.GetProperty("minInterval").GetDouble().Should().Be(1, "messages are counted whole");
        valueAxis.GetProperty("axisLabel").GetProperty("showMaxLabel").GetBoolean()
            .Should().BeFalse("the leader's total would sit next to the last round tick");

        var steps = json.GetProperty("options");
        steps.GetArrayLength().Should().Be(3);
        steps[1].GetProperty("title").GetProperty("text").GetString().Should().Be("Feb 2024");
        steps[1].GetProperty("series")[0].GetProperty("data").EnumerateArray().Select(total => total.GetDouble()).Should().Equal(70, 130);
    }

    [Fact]
    public void UnderReducedMotion_MovesNothingGradually()
    {
        // Arrange
        var race = new MemberRace(
            ["Jan 2024", "Feb 2024"], [new MemberRaceRunner("Ann", "#ff0000", [60, 70])], EndsWithQuietTail: false);

        // Act
        var json = Write(new RaceProbe(race, reducedMotion: true).Options);

        // Assert
        var baseOption = json.GetProperty("baseOption");
        baseOption.GetProperty("animation").GetBoolean().Should().BeFalse();
        baseOption.GetProperty("animationDurationUpdate").GetDouble().Should().Be(0);
        baseOption.GetProperty("series")[0].GetProperty("label").GetProperty("valueAnimation").GetBoolean().Should().BeFalse();
        baseOption.GetProperty("timeline")[0].GetProperty("autoPlay").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public void DrawsNothing_UntilTheMotionPreferenceIsKnown()
    {
        // Arrange
        var race = new MemberRace(
            ["Jan 2024", "Feb 2024"], [new MemberRaceRunner("Ann", "#ff0000", [60, 70])], EndsWithQuietTail: false);

        // Act
        var probe = new RaceProbe(race, reducedMotion: null);

        // Assert
        probe.Options.Should().BeNull();
    }

    private sealed class RaceProbe : MemberRaceChartComponent
    {
        public RaceProbe(MemberRace race, bool? reducedMotion)
        {
            Race = race;
            OnParametersSet();
            if (reducedMotion is { } reduced)
                UseMotionPreference(reduced);
        }

        public new ChartOptions? Options => base.Options;
    }
}
