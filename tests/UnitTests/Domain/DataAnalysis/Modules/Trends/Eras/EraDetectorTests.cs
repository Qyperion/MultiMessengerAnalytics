using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Trends.Eras;

using Xunit;

using static MultiMessengerAnalytics.Domain.DataAnalysis.StatisticsConstants.Eras;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Trends.Eras;

public class EraDetectorTests
{
    private static readonly DateTime FirstMonday = new(2024, 1, 1);

    private static readonly EraDimension[] VolumeOnly = [EraDimension.Volume];

    [Fact]
    public void AStepInVolume_CutsTheHistoryAtTheStep()
    {
        // Arrange
        var weeks = Weeks(seed: 1, (20, 50), (20, 10));

        // Act
        var eras = EraDetector.Analyze(weeks, VolumeOnly, BalancedPenaltyFactor).Eras;

        // Assert
        eras.Select(era => era.FirstPeriod).Should().Equal(0, 20);
        eras[1].Shifts.Should().ContainSingle().Which.Dimension.Should().Be(EraDimension.Volume);
    }

    [Fact]
    public void NoiseWithoutAStep_IsOneEra()
    {
        // Arrange
        var weeks = Weeks(seed: 2, (60, 50));

        // Act & Assert
        EraDetector.Analyze(weeks, VolumeOnly, MoreErasPenaltyFactor).Eras.Should().ContainSingle();
    }

    [Fact]
    public void AChangeOfBalance_AtTheSamePace_CutsTheHistory()
    {
        // Arrange: fifty messages every week, the first participant's half of them becoming seven tenths.
        var random = new Random(3);
        List<EraPeriod> weeks =
        [
            .. Enumerable.Range(0, 40).Select(index => Week(index, 50, firstParticipantMessages: (index < 20 ? 25 : 35) + random.Next(-2, 3))),
        ];

        // Act
        var eras = EraDetector.Analyze(weeks, [EraDimension.Volume, EraDimension.Balance], BalancedPenaltyFactor).Eras;

        // Assert
        eras.Select(era => era.FirstPeriod).Should().Equal(0, 20);
        eras[1].Shifts.Select(shift => shift.Dimension).Should().Equal(EraDimension.Balance);
    }

    [Fact]
    public void AShortDipBetweenTwoErasOfOneLevel_FoldsIntoThem()
    {
        // Arrange: the holidays — ten quiet weeks between two stretches of the same pace.
        var weeks = Weeks(seed: 4, (25, 50), (10, 5), (25, 50));

        // Act
        var eras = EraDetector.Analyze(weeks, VolumeOnly, BalancedPenaltyFactor).Eras;

        // Assert
        eras.Should().ContainSingle();
    }

    [Fact]
    public void AShortEraBetweenTwoThatDiffer_LeavesOneCutBetweenThem()
    {
        // Arrange
        var weeks = Weeks(seed: 5, (25, 50), (10, 20), (25, 5));

        // Act
        var eras = EraDetector.Analyze(weeks, VolumeOnly, BalancedPenaltyFactor).Eras;

        // Assert
        eras.Should().HaveCount(2);
        eras[0].LevelOf(EraDimension.Volume).Should().BeGreaterThan(30);
        eras[1].LevelOf(EraDimension.Volume).Should().BeLessThan(15);
    }

    [Fact]
    public void AShortEraAtTheStartOfTheHistory_Stays()
    {
        // Arrange
        var weeks = Weeks(seed: 6, (10, 5), (30, 50));

        // Act
        var eras = EraDetector.Analyze(weeks, VolumeOnly, BalancedPenaltyFactor).Eras;

        // Assert
        eras.Select(era => era.PeriodCount).Should().Equal(10, 30);
    }

    [Theory]
    [InlineData(EraDimension.Volume, 10, 13, true)]
    [InlineData(EraDimension.Volume, 10, 12.9, false)]
    [InlineData(EraDimension.Volume, 13, 10, true)]
    [InlineData(EraDimension.Volume, 0, 0.4, true)]
    [InlineData(EraDimension.Balance, 0.5, 0.571, true)]
    [InlineData(EraDimension.Balance, 0.5, 0.569, false)]
    [InlineData(EraDimension.Initiative, 0.6, 0.529, true)]
    [InlineData(EraDimension.ReplyTime, 10, 14, true)]
    [InlineData(EraDimension.ReplyTime, 10, 13.9, false)]
    [InlineData(EraDimension.MessageLength, 30, 36, true)]
    [InlineData(EraDimension.MessageLength, 20, 24.5, false)]
    [InlineData(EraDimension.MessageLength, 20, 24, false)]
    [InlineData(EraDimension.ActiveMembers, 2, 2.5, true)]
    [InlineData(EraDimension.ActiveMembers, 1.6, 2, false)]
    public void IsWorthNaming_FromItsThresholdOn(EraDimension dimension, double from, double to, bool named) =>
        EraDetector.IsWorthNaming(dimension, from, to).Should().Be(named);

    [Fact]
    public void Levels_AreInTheMeasuresOwnUnits()
    {
        // Arrange: 40 messages a week, 30 of them the first participant's, 10 texts of 12 chars, answers of 2 and 4 min.
        List<EraPeriod> weeks =
        [
            .. Enumerable.Range(0, 16).Select(index =>
                Week(index, 40, firstParticipantMessages: 30, textMessages: 10, textChars: 120, answers: [2, 4, 4, 2])),
        ];
        EraDimension[] dimensions = [EraDimension.Volume, EraDimension.Balance, EraDimension.ReplyTime, EraDimension.MessageLength];

        // Act
        var era = EraDetector.Analyze(weeks, dimensions, BalancedPenaltyFactor).Eras.Should().ContainSingle().Subject;

        // Assert
        era.LevelOf(EraDimension.Volume).Should().Be(40);
        era.LevelOf(EraDimension.Balance).Should().Be(0.75);
        era.LevelOf(EraDimension.ReplyTime).Should().Be(3);
        era.LevelOf(EraDimension.MessageLength).Should().Be(12);
        era.Messages.Should().Be(16 * 40);
        era.From.Should().Be(FirstMonday);
        era.To.Should().Be(FirstMonday.AddDays(7 * 16));
    }

    [Fact]
    public void ABusyWeekInFour_LiftsTheMeanAboveTheMiddleWeek()
    {
        // Arrange
        List<EraPeriod> weeks = [.. Enumerable.Range(0, 16).Select(index => Week(index, index % 4 == 3 ? 60 : 40))];

        // Act
        var era = EraDetector.Analyze(weeks, VolumeOnly, BalancedPenaltyFactor).Eras.Should().ContainSingle().Subject;

        // Assert
        era.LevelOf(EraDimension.Volume).Should().Be(45);
        era.MedianMessages.Should().Be(40);
        era.TypicalMessagesLow.Should().Be(40);
        era.TypicalMessagesHigh.Should().Be(45);
    }

    [Fact]
    public void AHistoryShorterThanTwoShortestEras_HasNone()
    {
        // Act & Assert
        EraDetector.Analyze(Weeks(seed: 7, (2 * MinWeeksInEra - 1, 50)), VolumeOnly, BalancedPenaltyFactor).HasEras.Should().BeFalse();
        EraDetector.Analyze(Weeks(seed: 7, (2 * MinWeeksInEra, 50)), VolumeOnly, BalancedPenaltyFactor).HasEras.Should().BeTrue();
    }

    // Messages a week around each level, a few either way.
    private static List<EraPeriod> Weeks(int seed, params (int Weeks, int Messages)[] stretches)
    {
        var random = new Random(seed);
        return
        [
            .. stretches
                .SelectMany(stretch => Enumerable.Repeat(stretch.Messages, stretch.Weeks))
                .Select((messages, index) => Week(index, Math.Max(0, messages + random.Next(-3, 4)))),
        ];
    }

    private static EraPeriod Week(
        int index, int messages, int firstParticipantMessages = 0, int textMessages = 0, long textChars = 0, double[]? answers = null)
    {
        var week = new EraPeriod
        {
            Start = FirstMonday.AddDays(7 * index),
            Messages = messages,
            FirstParticipantMessages = firstParticipantMessages,
            TextMessages = textMessages,
            TextChars = textChars,
        };
        week.Answers.AddRange(answers ?? []);
        return week;
    }
}
