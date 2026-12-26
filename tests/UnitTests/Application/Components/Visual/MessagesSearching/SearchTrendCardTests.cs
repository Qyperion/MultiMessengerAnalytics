using ApexCharts;

using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual.MessagesSearching;
using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual.MessagesSearching;

public class SearchTrendCardTests
{
    private static readonly SearchTrendMember Ann = new("1", "Ann");
    private static readonly SearchTrendMember Bob = new("2", "Bob");

    [Fact]
    public void TheSummary_DatesTheFirstAndLastMatchOnTheClock_AsTheTableAndTheSearchDo()
    {
        // Arrange — 00:47 on 1 February falls before the 04:00 day start, so its statistics day is 31 January.
        var card = CardProbe.Of(
            Match(Ann, new DateTime(2023, 2, 1, 0, 47, 0)),
            Match(Bob, new DateTime(2023, 2, 20, 3, 15, 0)));

        // Act
        card.SetParameters();

        // Assert
        card.Summary.Should().StartWith($"First: {DateFormat.Day(new DateOnly(2023, 2, 1))} · Last: {DateFormat.Day(new DateOnly(2023, 2, 20))} · ");
    }

    [Fact]
    public void AFewMatchesAMonth_StepTheCountAxisByWholeMatches()
    {
        // Arrange
        var card = CardProbe.Of(
            Match(Ann, new DateTime(2023, 2, 3, 12, 0, 0)),
            Match(Bob, new DateTime(2023, 3, 9, 12, 0, 0)));

        // Act
        card.SetParameters();

        // Assert
        var axis = card.Axis;
        axis.Min.Should().Be(0);
        axis.Max.Should().Be(1);
        axis.TickAmount.Should().Be(1);
    }

    private static MessageViewModel Match(SearchTrendMember from, DateTime date) =>
        new(new Message { MessageId = $"{from.Id}-{date.Ticks}", FromId = from.Id, Date = date, Text = "hit" }, from.Name);

    private sealed class CardProbe : SearchTrendCardComponent
    {
        public string Summary => SummaryLine;

        public YAxis Axis => ChartOptions.Yaxis[0];

        public static CardProbe Of(params MessageViewModel[] matches) => new()
        {
            Matches = matches,
            Members = [Ann, Bob],
            Covered = new CoveredDays(new DateTime(2023, 1, 17), new DateTime(2023, 4, 15)),
            Searched = new SearchedDays(new DateOnly(2023, 2, 1), new DateOnly(2023, 2, 28)),
            ColorMap = new Dictionary<string, string> { [Ann.Id] = "#1890ff", [Bob.Id] = "#52c41a" },
        };

        public void SetParameters() => OnParametersSet();
    }
}
