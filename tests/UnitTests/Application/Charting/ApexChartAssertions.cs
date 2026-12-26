using ApexCharts;

using AwesomeAssertions;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

internal static class ApexChartAssertions
{
    public static string Line(this MultiLineText text) => ((List<string>)text).Should().ContainSingle().Subject;

    public static void AssertToolbar<TViewModel>(ApexChartOptions<TViewModel> options, bool zoom)
        where TViewModel : class
    {
        var toolbar = options.Chart.Toolbar.Should().BeOfType<Toolbar>().Subject;
        toolbar.Show.Should().BeTrue();
        var tools = toolbar.Tools.Should().BeOfType<Tools>().Subject;
        tools.Download.Should().Be(true);
        tools.Zoom.Should().Be(zoom);
        tools.Zoomin.Should().Be(zoom);
        tools.Zoomout.Should().Be(zoom);
        tools.Pan.Should().Be(zoom);
        tools.Reset.Should().Be(zoom);
        options.Chart.Zoom.Should().BeOfType<Zoom>().Which.Enabled.Should().Be(zoom);
    }
}
