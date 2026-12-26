using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Models.Global;
using MultiMessengerAnalytics.Application.Pages.Global.Tabs;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Pages.Global.Tabs;

public class GlobalOverTimeTabTests
{
    private const int Folding = GroupPresentationContext.DefaultTopK + 2;

    private static readonly DateTime Day = new(2024, 1, 5);

    [Theory]
    [InlineData(DialogKind.Private, OverTimeMetric.Messages, "The stacked total equals the “All” line above.")]
    [InlineData(DialogKind.Group, OverTimeMetric.Messages, "The stacked total is the “All” line above, off by default — turn it on in the legend.")]
    [InlineData(DialogKind.Private, OverTimeMetric.Characters, null)]
    [InlineData(DialogKind.Group, OverTimeMetric.Characters, null)]
    public void StackedTotal_IsComparedWithTheLineAbove_OnlyWhileItCountsMessages(DialogKind scope, OverTimeMetric metric, string? reading)
    {
        // Arrange
        var tab = new TestTab(chats: 2, scope) { Metric = metric };

        // Act & Assert
        tab.TotalReading.Should().Be(reading);
    }

    [Theory]
    [InlineData(2, "Every chat stacked per period.", "Monthly message volume per chat.")]
    [InlineData(GroupPresentationContext.DefaultTopK, "Every chat stacked per period.", "Monthly message volume per chat.")]
    [InlineData(GroupPresentationContext.DefaultTopK + 1, "Every chat stacked per period.", "Monthly message volume per chat.")]
    [InlineData(
        Folding, "The 10 busiest chats stacked per period; the rest fold into “Others”.",
        "Monthly message volume per chat — the 10 busiest chats plus “Others”.")]
    public void Others_AreSpokenOf_OnlyWhenSomeChatsFoldIntoThem(int chats, string bars, string stream)
    {
        // Arrange
        var tab = new TestTab(chats);

        // Act & Assert
        tab.Bars.Should().Be(bars);
        tab.Stream.Should().Be(stream);
    }

    [Theory]
    [InlineData(OverTimeMetric.Messages)]
    [InlineData(OverTimeMetric.Characters)]
    public void Activity_IsMeasuredFromZero(OverTimeMetric metric) =>
        new TestTab(chats: 2) { Metric = metric }.ActivityAxisStart.Should().Be(0);

    private sealed class TestTab : GlobalOverTimeTabComponent
    {
        public TestTab(int chats, DialogKind scope = DialogKind.Private)
        {
            AppState = new ScopedAppState();
            Scope = scope;
            Result = new GlobalAnalysisResult([.. Enumerable.Range(1, chats).Select(chat => Summaries.FromDays($"chat-{chat}", [(Day, 5)], scope))]);
        }

        public OverTimeMetric Metric
        {
            set => ActivityMetric = value;
        }

        public object? ActivityAxisStart => ActivityOptions.Yaxis[0].Min;

        public string? TotalReading => StackedTotalReading;

        public string Bars => StackedReading;

        public string Stream => StreamReading;
    }
}
