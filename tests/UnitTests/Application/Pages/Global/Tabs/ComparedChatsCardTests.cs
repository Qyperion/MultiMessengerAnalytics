using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global.Tabs;

public class ComparedChatsCardTests
{
    [Fact]
    public void TheChatsMonths_AreMeasuredFromZero()
    {
        // Arrange
        var day = new DateTime(2024, 5, 14);
        var result = Summaries.Result(Summaries.FromDays("a", [(day, 900)]), Summaries.FromDays("b", [(day, 800)]));

        // Act
        var card = new CardProbe(result);

        // Assert
        card.AxisStart.Should().Be(0);
    }

    private sealed class CardProbe : ComparedChatsCardComponent
    {
        public CardProbe(GlobalAnalysisResult result)
        {
            Presentation = new GlobalPresentationContext(result);
            Help = MetricHelpContext.Of(new StatisticsConfiguration(), result.Options);
            Today = new DateOnly(2026, 5, 20);
            OnParametersSet();
        }

        public object? AxisStart => Comparison is { } comparison ? ChartOptionsFor(comparison).Yaxis[0].Min : null;
    }
}
