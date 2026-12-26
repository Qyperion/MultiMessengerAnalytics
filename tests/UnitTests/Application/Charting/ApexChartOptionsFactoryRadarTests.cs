using ApexCharts;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Volume;

using Xunit;

using static MultiMessengerAnalytics.Application.Charting.ApexChartOptionsFactory;

namespace MultiMessengerAnalytics.UnitTests.Application.Charting;

public class ApexChartOptionsFactoryRadarTests
{
    [Fact]
    public void LeaderRelativeRadar_RunsEveryAxisFromZeroToTheLeader_InFifths()
    {
        // Act
        var options = CreateLeaderRelativeRadarOptions<ChartPoint>([UserColorsPalette.Primary, UserColorsPalette.Secondary]);

        // Assert
        var valueAxis = options.Yaxis.Should().ContainSingle().Subject;
        valueAxis.Min.Should().Be(0);
        valueAxis.Max.Should().Be(1);
        valueAxis.TickAmount.Should().Be(5);
        options.Colors.Should().Equal(UserColorsPalette.Primary, UserColorsPalette.Secondary);
        options.Legend.Position.Should().Be(LegendPosition.Right);
    }
}
