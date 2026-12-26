using AwesomeAssertions;

using BlazorECharts.WordCloud;

using MultiMessengerAnalytics.Application.Charting;
using MultiMessengerAnalytics.Application.Models;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class WordCloudChartTests
{
    [Fact]
    public void Options_IsANewInstanceEachTime_WithTheWordsAndShape()
    {
        // Arrange
        var first = WordCloudChart.Options([WordCloudChart.Word("hello", 3)], CloudShape.Diamond);

        // Act
        var second = WordCloudChart.Options([WordCloudChart.Word("world", 5)], CloudShape.Star);

        // Assert
        second.Should().NotBeSameAs(first, "the chart redraws only when its options are another object");
        var cloud = second.Series!.Value.Items.Should().ContainSingle().Which.Should().BeOfType<WordCloudSeriesOption>().Subject;
        cloud.Shape!.Value.TryGet(out string? keyword).Should().BeTrue();
        keyword.Should().Be("star");
        cloud.Data!.Select(word => word.Name).Should().Equal("world");
    }

    [Fact]
    public void KeywordOf_NamesEveryShapeThePickerOffers_AsTheWordCloudSeriesSpellsIt()
    {
        // Act
        var keywords = Enum.GetValues<CloudShape>().Select(WordCloudChart.KeywordOf);

        // Assert
        keywords.Should().Equal("diamond", "pentagon", "circle", "triangle", "star");
    }

    [Fact]
    public void Options_WriteTheShapeKeywordAndTheWords()
    {
        // Arrange
        var options = WordCloudChart.Options([WordCloudChart.Word("hello", 3), WordCloudChart.Word("world", 2)], CloudShape.Pentagon);

        // Act
        var json = Write(options);

        // Assert
        var series = json.GetProperty("series");
        series.GetProperty("type").GetString().Should().Be("wordCloud");
        series.GetProperty("shape").GetString().Should().Be("pentagon");
        series.GetProperty("data").GetArrayLength().Should().Be(2);
    }
}
