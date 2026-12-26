using AwesomeAssertions;

using BlazorECharts.Options;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Pages.Dialogs;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.TestSupport.EChartJson;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Dialogs;

public class PeriodFilterTests
{
    [Fact]
    public void Timeline_NamesEachYearUnderItsFirstMonth()
    {
        // Act
        var json = Write(new TimelineProbe().Options);

        // Assert
        var axisLabel = json.GetProperty("xAxis").GetProperty("axisLabel");
        axisLabel.GetProperty("customValues").EnumerateArray().Select(index => index.GetInt32()).Should().Equal(0);
        json.GetProperty("brush").GetProperty("brushType").GetString().Should().Be("lineX");
    }

    private sealed class TimelineProbe : PeriodFilterComponent
    {
        public TimelineProbe()
        {
            History = Analyses.PrivateChat("d", "d", ThreeMemberChat.Messages, ThreeMemberChat.Users);
            Period = AnalysisPeriod.AllTime;
            Today = new DateOnly(2024, 1, 31);
            OnParametersSet();
        }

        public ChartOptions Options => TimelineOptions;
    }
}
