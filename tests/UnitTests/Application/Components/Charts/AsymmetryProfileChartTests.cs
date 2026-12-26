using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Charts;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Charts;

public class AsymmetryProfileChartTests
{
    [Fact]
    public void WritesABarPerRowFromTheEvenLine_ColoredAndLabelledByItsSide()
    {
        // Arrange
        var profile = new AsymmetryProfile("Ann", "Bob",
        [
            new AsymmetryRow("Messages", null, "200", "100", 2, "2,00×"),
            new AsymmetryRow("Links", null, "1", "40", 0.025, "0,03×"),
        ]);

        // Act
        var json = Write(AsymmetryProfileChartComponent.Build(profile, "#111111", "#222222"));

        // Assert
        json.GetProperty("title").EnumerateArray().Select(title => title.GetProperty("text").GetString())
            .Should().Equal("← Bob more", "Ann more →");
        json.GetProperty("xAxis").GetProperty("min").GetDouble().Should().Be(-AsymmetryProfileChartComponent.AxisDoublings);
        json.GetProperty("xAxis").GetProperty("max").GetDouble().Should().Be(AsymmetryProfileChartComponent.AxisDoublings);
        json.GetProperty("yAxis").GetProperty("data").EnumerateArray().Select(name => name.GetString()).Should().Equal("Messages", "Links");
        var series = json.GetProperty("series");
        series.GetProperty("type").GetString().Should().Be("bar");
        series.GetProperty("markLine").GetProperty("data")[0].GetProperty("xAxis").GetDouble().Should().Be(0);
        var toAnn = series.GetProperty("data")[0];
        toAnn.GetProperty("value").GetDouble().Should().Be(1);
        toAnn.GetProperty("itemStyle").GetProperty("color").GetString().Should().Be("#111111");
        toAnn.GetProperty("label").GetProperty("position").GetString().Should().Be("right");
        var toBob = series.GetProperty("data")[1];
        toBob.GetProperty("value").GetDouble().Should().Be(-AsymmetryProfileChartComponent.AxisDoublings, "the bar stops at the end of the axis");
        toBob.GetProperty("itemStyle").GetProperty("color").GetString().Should().Be("#222222");
        toBob.GetProperty("label").GetProperty("position").GetString().Should().Be("insideLeft", "past the axis end it would cover the names");
        toBob.GetProperty("label").GetProperty("formatter").GetString().Should().Be(NumberFormat.Times(40));
        TooltipLines(toBob).Should().Equal("Links", "Ann: 1", "Bob: 40", "0,03×");
    }

    [Fact]
    public void TearsOnlyTheEndOfABarCutAtTheAxisEnd_AndStepsItsNumberPastTheTear()
    {
        // Arrange
        var profile = new AsymmetryProfile("Ann", "Bob",
        [
            new AsymmetryRow("Messages", null, "200", "100", 2, "2,00×"),
            new AsymmetryRow("Links", null, "1", "22", 1 / 22.0, "0,05×"),
            new AsymmetryRow("Media", null, "40", "1", 40, "40,00×"),
            new AsymmetryRow("Edits", null, "16", "1", 16, "16,00×"),
            new AsymmetryRow("Calls", null, "20", "1", 20, "20,00×"),
        ]);

        // Act
        var json = Write(AsymmetryProfileChartComponent.Build(profile, "#111111", "#222222"));

        // Assert
        var series = json.GetProperty("series");
        var tears = series.GetProperty("markPoint").GetProperty("data").EnumerateArray().ToList();
        tears.Select(tear => tear.GetProperty("coord")[1].GetDouble()).Should().Equal([1, 2, 4], "a bar of exactly 16× ends where it should");
        tears.Select(tear => tear.GetProperty("coord")[0].GetDouble()).Should().Equal(
            -AsymmetryProfileChartComponent.AxisDoublings, AsymmetryProfileChartComponent.AxisDoublings, AsymmetryProfileChartComponent.AxisDoublings);
        tears[0].GetProperty("symbolOffset")[0].GetDouble().Should().BePositive("the left end's tear lies inside the bar, right of the axis end");
        tears[1].GetProperty("symbolOffset")[0].GetDouble().Should().BeNegative();
        series.GetProperty("markPoint").GetProperty("silent").GetBoolean().Should().BeTrue();
        var data = series.GetProperty("data");
        double Distance(int row) => data[row].GetProperty("label").GetProperty("distance").GetDouble();
        Distance(1).Should().BeGreaterThan(Distance(0), "the number steps past the tear");
        Distance(3).Should().Be(Distance(0));
        data[1].GetProperty("label").GetProperty("formatter").GetString().Should().Be(NumberFormat.Times(22), "the label keeps the real number");
    }

    [Theory]
    [InlineData(11, "left", "right")]
    [InlineData(14.21, "insideLeft", "insideRight")]
    public void PutsTheNumberInsideABarThatLeavesNoRoomBeforeTheNames_OnEitherSide(double times, string towardSecond, string towardFirst)
    {
        // Arrange
        var profile = new AsymmetryProfile("Ann", "Bob",
        [
            new AsymmetryRow("Messages", null, "1", "2", 1 / times, ""),
            new AsymmetryRow("Links", null, "2", "1", times, ""),
        ]);

        // Act
        var json = Write(AsymmetryProfileChartComponent.Build(profile, "#111111", "#222222"));

        // Assert
        var data = json.GetProperty("series").GetProperty("data");
        data.EnumerateArray().Select(bar => bar.GetProperty("label").GetProperty("position").GetString())
            .Should().Equal(towardSecond, towardFirst);
    }

    [Fact]
    public void WritesALevelRowAsItsNumberOnTheEvenLine_WithoutABar()
    {
        // Arrange
        var profile = new AsymmetryProfile("Ann", "Bob",
        [
            new AsymmetryRow("Average message length", null, "30,17", "30,31", 30.17 / 30.31, "1,00×"),
            new AsymmetryRow("Messages", null, "200", "100", 2, "2,00×"),
        ]);

        // Act
        var json = Write(AsymmetryProfileChartComponent.Build(profile, "#111111", "#222222"));

        // Assert
        var series = json.GetProperty("series");
        series.GetProperty("markLine").GetProperty("z").GetDouble().Should().BeLessThan(2, "the level row's label covers the line");
        var level = series.GetProperty("data")[0];
        level.GetProperty("value").GetDouble().Should().Be(0);
        level.TryGetProperty("itemStyle", out _).Should().BeFalse("a level row has no side to take a color from");
        level.GetProperty("label").GetProperty("position").GetString().Should().Be("inside");
        level.GetProperty("label").GetProperty("formatter").GetString().Should().Be(NumberFormat.Times(1));
        TooltipLines(level).Should().Equal("Average message length", "Ann: 30,17", "Bob: 30,31", "1,00×");
        var neighbour = series.GetProperty("data")[1];
        neighbour.GetProperty("value").GetDouble().Should().Be(1);
        neighbour.GetProperty("itemStyle").GetProperty("color").GetString().Should().Be("#111111");
        neighbour.GetProperty("label").GetProperty("position").GetString().Should().Be("right");
    }
}
