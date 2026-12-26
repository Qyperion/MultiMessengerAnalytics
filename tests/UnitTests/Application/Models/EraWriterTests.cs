using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using System.Text.RegularExpressions;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public partial class EraWriterTests : IDisposable
{
    private static readonly EraWriter Writer = new("Alice", toTheSecond: true);

    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    [Theory]
    [InlineData(EraDimension.Volume, 20, 40, "Messages rose from 20 to 40 a week (2×).")]
    [InlineData(EraDimension.Volume, 40, 20, "Messages fell from 40 to 20 a week (2×).")]
    [InlineData(EraDimension.Balance, 0.48, 0.61, "Alice's share of messages grew from 48% to 61%.")]
    [InlineData(EraDimension.Balance, 0.48, 0.39, "Alice's share of messages fell from 48% to 39%.")]
    [InlineData(EraDimension.ReplyTime, 2, 5, "Answers got slower: the median went from 2m to 5m.")]
    [InlineData(EraDimension.ReplyTime, 5, 2, "Answers got faster: the median went from 5m to 2m.")]
    [InlineData(EraDimension.Initiative, 0.39, 0.57, "Alice took the initiative more often: 39% of initiatives became 57%.")]
    [InlineData(EraDimension.Initiative, 0.57, 0.39, "Alice took the initiative less often: 57% of initiatives became 39%.")]
    [InlineData(EraDimension.MessageLength, 20, 30, "Messages got longer: from 20 to 30 chars on average.")]
    [InlineData(EraDimension.MessageLength, 30, 20, "Messages got shorter: from 30 to 20 chars on average.")]
    [InlineData(EraDimension.ActiveMembers, 2, 4, "More members wrote each week: from 2 to 4.")]
    [InlineData(EraDimension.ActiveMembers, 4, 2, "Fewer members wrote each week: from 4 to 2.")]
    public void EachMeasure_IsToldEitherWay(EraDimension dimension, double before, double after, string sentence) =>
        Writer.WhatChanged(Second(new EraShift(dimension, before, after, Score: 5))).Should().Be(sentence);

    [Fact]
    public void ASilence_IsToldAlone_AheadOfAClearerShift()
    {
        // Arrange
        var era = Second(
            new EraShift(EraDimension.Balance, 0.5, 0.9, Score: 9),
            new EraShift(EraDimension.Volume, 20, 0.2, Score: 3));

        // Act & Assert
        Writer.WhatChanged(era).Should().Be("The chat fell nearly silent, from 20 messages a week.");
    }

    [Fact]
    public void AFallIntoAnEraWithoutAMessage_IsToldAsSilence_NotAsNearSilence()
    {
        // Arrange
        var era = Era(index: 1, volume: 0) with { Shifts = [new EraShift(EraDimension.Volume, 59, 0, Score: 9)] };

        // Act & Assert
        Writer.WhatChanged(era).Should().Be("The chat fell silent, from 59 messages a week.");
    }

    [Fact]
    public void AReturnFromSilence_IsToldAlone()
    {
        // Arrange
        var era = Second(
            new EraShift(EraDimension.MessageLength, 10, 40, Score: 9),
            new EraShift(EraDimension.Volume, 0.1, 12, Score: 3));

        // Act & Assert
        Writer.WhatChanged(era).Should().Be("The chat came back: about 12 messages a week.");
    }

    [Theory]
    [InlineData(0.04, 0.34, "The chat came back: about 0.3 messages a week.")]
    [InlineData(0.34, 0.04, "The chat fell nearly silent, from 0.3 messages a week.")]
    public void AMoveBetweenTwoNearSilences_IsToldByItsDirection(double before, double after, string sentence) =>
        Writer.WhatChanged(Second(new EraShift(EraDimension.Volume, before, after, Score: 3))).Should().Be(sentence);

    [Fact]
    public void TheClearestTwoShifts_AreTold_InTheOrderOfTheirScore()
    {
        // Arrange
        var era = Second(
            new EraShift(EraDimension.ReplyTime, 2, 5, Score: 6),
            new EraShift(EraDimension.Volume, 20, 40, Score: 4),
            new EraShift(EraDimension.MessageLength, 20, 30, Score: 2));

        // Act & Assert
        Writer.WhatChanged(era).Should().Be(
            "Answers got slower: the median went from 2m to 5m. Messages rose from 20 to 40 a week (2×).");
    }

    [Fact]
    public void TheFirstEra_IsWhereTheHistoryStarts() =>
        Writer.WhatChanged(Era(index: 0)).Should().Be("Where the history starts.");

    [Fact]
    public void ThePeriodsFirstEra_IsWhereThePeriodStarts() =>
        new EraWriter("Alice", toTheSecond: true, wholeHistory: false).WhatChanged(Era(index: 0)).Should().Be("Where the period starts.");

    [Fact]
    public void NoSentence_UsesAPronoun()
    {
        // Arrange
        var sentences = new List<string>();
        foreach (var dimension in Enum.GetValues<EraDimension>())
            foreach (var (before, after) in new[] { (0.2, 0.6), (0.6, 0.2), (20.0, 40.0), (40.0, 20.0), (0.1, 30.0), (30.0, 0.1) })
                sentences.Add(Writer.WhatChanged(Second(new EraShift(dimension, before, after, Score: 1))));
        sentences.Add(EraWriter.CurrentEra(Era(index: 2, volume: 12, low: 8, high: 15)));
        sentences.Add(EraWriter.CurrentEra(Era(index: 2, volume: 0.1)));
        sentences.Add(EraWriter.CurrentEra(Era(index: 2, volume: 9, low: 1, high: 4, median: 2)));
        sentences.Add(EraWriter.WhatChangedRule(Enum.GetValues<EraDimension>()));
        sentences.Add(EraWriter.WhatChangedHint);
        foreach (var dimension in Enum.GetValues<EraDimension>())
            sentences.Add(Writer.ColumnHintOf(dimension, "1h", "6h") ?? string.Empty);

        // Assert
        sentences.Should().NotContain(sentence => Pronoun().IsMatch(sentence));
    }

    [Fact]
    public void TheCurrentEra_TellsWhenItBegan_HowLongItHasRun_AndItsUsualWeeks() =>
        EraWriter.CurrentEra(Era(index: 2, volume: 12, low: 8, high: 15)).Should().Be(
            "The latest era began on 01/01/2024 and has run 10 weeks: about 12 messages a week, from 8 to 15 in the middle half of its weeks.");

    [Fact]
    public void ACurrentEraOfMostlySilentWeeks_GivesNoRangeOfZeros() =>
        EraWriter.CurrentEra(Era(index: 2, volume: 0.8, low: 0, high: 0.5, median: 0)).Should().Be(
            "The latest era began on 01/01/2024 and has run 10 weeks: about 0.8 messages a week, with most of its weeks silent.");

    [Fact]
    public void ACurrentEraWithMoreThanHalfItsWeeksSilent_SaysSo_ThoughItsBusierQuarterHeldMore() =>
        EraWriter.CurrentEra(Era(index: 2, volume: 3.9, low: 0, high: 2, median: 0)).Should().Be(
            "The latest era began on 01/01/2024 and has run 10 weeks: about 3.9 messages a week, with most of its weeks silent.");

    [Fact]
    public void ACurrentEraWhoseMeanIsAboveItsMiddleHalf_GivesItsMedianInstead() =>
        EraWriter.CurrentEra(Era(index: 2, volume: 9, low: 1, high: 4, median: 2)).Should().Be(
            "The latest era began on 01/01/2024 and has run 10 weeks: about 9 messages a week on average, though half of its weeks held 2 or fewer.");

    [Fact]
    public void ThePeriodsLastEra_WhoseMeanIsAboveItsMiddleHalf_GivesItsMedianInstead() =>
        EraWriter.CurrentEra(Era(index: 2, volume: 9, low: 1, high: 4, median: 2), stillRuns: false).Should().Be(
            "The period's last era began on 01/01/2024 and ran 10 weeks: about 9 messages a week on average, though half of its weeks held 2 or fewer.");

    [Fact]
    public void ThePeriodsLastEra_EndedWithAPeriodThatEndedBeforeToday() =>
        EraWriter.CurrentEra(Era(index: 2, volume: 12, low: 8, high: 15), stillRuns: false).Should().Be(
            "The period's last era began on 01/01/2024 and ran 10 weeks: about 12 messages a week, from 8 to 15 in the middle half of its weeks.");

    [Fact]
    public void ANearlySilentCurrentEra_SaysSo() =>
        EraWriter.CurrentEra(Era(index: 2, volume: 0.1)).Should().Be(
            "The latest era began on 01/01/2024: next to no messages for 10 weeks.");

    [Fact]
    public void ACurrentEraWithoutAMessage_SaysThereWereNone() =>
        EraWriter.CurrentEra(Era(index: 2, volume: 0, low: 0, high: 0, median: 0)).Should().Be(
            "The latest era began on 01/01/2024: no messages for 10 weeks.");

    [Theory]
    [InlineData(true, 1.6167, "1m 37s")]
    [InlineData(false, 1.6167, "1m")]
    [InlineData(false, 0.5, "<1m")]
    [InlineData(true, 0.001, "<1s")]
    public void AnAnswerTime_ReadsToTheSecond_OnlyWhereTheTimesAreKnownSo(bool toTheSecond, double minutes, string text) =>
        new EraWriter("Alice", toTheSecond).Format(EraDimension.ReplyTime, minutes).Should().Be(text);

    [Fact]
    public void TheWhatChangedRule_NamesTheLeastMoveOfEachShownMeasure() =>
        EraWriter.WhatChangedRule([EraDimension.Volume, EraDimension.Balance, EraDimension.MessageLength]).Should().Be(
            "A measure is named when its level moved far enough from the era before, up or down — messages by 1.30×, the share of messages by "
            + "7 points and the length by 1.20× (at least 5 chars) — the clearest first, at most 2; a fall into silence or a return from it is "
            + "named alone.");

    [GeneratedRegex(@"\b(?:he|she|his|her|hers|him|they|their|them)\b", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Pronoun();

    private static Era Second(params EraShift[] shifts) => Era(index: 1) with { Shifts = shifts };

    private static Era Era(int index, double volume = 10, double low = 5, double high = 15, double median = 10) => new()
    {
        Index = index,
        FirstPeriod = 0,
        PeriodCount = 10,
        From = new DateTime(2024, 1, 1),
        To = new DateTime(2024, 3, 11),
        Messages = (int)(volume * 10),
        Levels = new Dictionary<EraDimension, double?> { [EraDimension.Volume] = volume },
        TypicalMessagesLow = low,
        TypicalMessagesHigh = high,
        MedianMessages = median,
    };
}
