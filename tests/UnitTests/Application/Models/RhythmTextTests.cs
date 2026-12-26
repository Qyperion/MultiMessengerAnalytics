using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Conversations;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class RhythmTextTests
{
    private static readonly DateTime Morning = new(2024, 3, 12, 8, 0, 0);

    [Fact]
    public void Labeled_PutsTheWordOfTheBandBeforeTheNumber()
    {
        // Act & Assert
        RhythmText.Labeled(0.3).Should().Be($"fairly even · {NumberFormat.Decimal2(0.3)}");
        RhythmText.Labeled(0.62).Should().Be($"bursts · {NumberFormat.Decimal2(0.62)}");
        RhythmText.Labeled(0.8).Should().Be($"sharp bursts · {NumberFormat.Decimal2(0.8)}");
    }

    [Fact]
    public void LongBreaks_SayNone_WithoutABreak_AndADash_WithoutMessages()
    {
        // Act & Assert
        RhythmText.LongBreaks(Rhythm(Morning, Morning.AddDays(3))).Should().Be("none");
        RhythmText.LongBreaks(Rhythm()).Should().Be(Placeholder.Missing);
        RhythmText.DaysWithMessages(Rhythm()).Should().Be(Placeholder.Missing);
        RhythmText.AcrossDays(Rhythm()).Should().BeEmpty();
    }

    [Fact]
    public void LongBreaks_CountTheBreaks_AndTheirShareOfTheTime()
    {
        // Arrange
        var rhythm = Rhythm(Morning, Morning.AddDays(1), Morning.AddDays(51), Morning.AddDays(99));

        // Act & Assert
        RhythmText.LongBreaks(rhythm).Should().Be($"2 · {NumberFormat.Percent(96.0 / 100)} of the time");
        RhythmText.DaysWithMessages(rhythm).Should().Be($"{NumberFormat.Percent(0.04)} of 100");
        RhythmText.AcrossDays(rhythm).Should().Be(
            $"Across days, messages on {NumberFormat.Percent(0.04)} of 100 days; 2 breaks of a month or more took " +
            $"{NumberFormat.Percent(96.0 / 100)} of the time.");
    }

    private static RhythmStatistics Rhythm(params DateTime[] moments) =>
        new(
            [.. moments.Select((moment, index) => TestMessages.Text($"{index}", "u1", moment))],
            DayBoundary.Default);
}
