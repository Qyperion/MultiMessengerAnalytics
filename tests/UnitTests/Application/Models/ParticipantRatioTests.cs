using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class ParticipantRatioTests : IDisposable
{
    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    private static readonly TableStatItem MessagesRow =
        new("Messages", stats => stats.CountStatistics.MessagesCount.ToString(CultureInfo.InvariantCulture), Magnitude: stats => stats.CountStatistics.MessagesCount);

    private static readonly TableStatItem TextRow = new("First message", _ => "01.01.2024");

    [Fact]
    public void PairFor_TwoParticipantsWithNumericRow_ReturnsThemInColumnOrder()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "a", "a", "b");

        // Act
        var pair = ParticipantRatio.PairFor([MessagesRow], stats.UsersStatistics);

        // Assert
        var participants = stats.UsersStatistics.Where(user => user.User is not null).ToList();
        pair.Should().Be((participants[0], participants[1]));
    }

    [Fact]
    public void PairFor_ThreeParticipants_HasNoRatioColumn()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Group, "a", "b", "c");

        // Act & Assert
        ParticipantRatio.PairFor([MessagesRow], stats.UsersStatistics).Should().BeNull();
    }

    [Fact]
    public void PairFor_NoNumericRow_HasNoRatioColumn()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "b");

        // Act & Assert
        ParticipantRatio.PairFor([TextRow], stats.UsersStatistics).Should().BeNull();
    }

    [Fact]
    public void Format_DividesTheFirstParticipantByTheSecond()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "a", "a", "b", "b");
        var (first, second) = ParticipantRatio.PairFor([MessagesRow], stats.UsersStatistics)!.Value;
        var (numerator, denominator) = (first.CountStatistics.MessagesCount, second.CountStatistics.MessagesCount);

        // Act
        var ratio = ParticipantRatio.Format(MessagesRow, first, second);

        // Assert
        ratio.Should().Be(((double)numerator / denominator).ToString("N2", CultureInfo.InvariantCulture) + "×");
    }

    [Fact]
    public void Format_RowWithoutMagnitude_IsNotComparable()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "b");
        var (first, second) = ParticipantRatio.PairFor([MessagesRow], stats.UsersStatistics)!.Value;

        // Act & Assert
        ParticipantRatio.Format(TextRow, first, second).Should().Be("—");
    }

    [Fact]
    public void Format_UnnamedSeparatorRow_StaysEmpty()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "b");
        var (first, second) = ParticipantRatio.PairFor([MessagesRow], stats.UsersStatistics)!.Value;

        // Act & Assert
        ParticipantRatio.Format(new TableStatItem(" ", _ => string.Empty), first, second).Should().BeEmpty();
    }

    [Fact]
    public void Format_NothingOnEitherSide_IsNotComparable()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "b");
        var (first, second) = ParticipantRatio.PairFor([MessagesRow], stats.UsersStatistics)!.Value;
        var callsRow = new TableStatItem("Calls", _ => "0", Magnitude: user => user.CallStatistics.TotalCallsCount);

        // Act & Assert
        ParticipantRatio.Format(callsRow, first, second).Should().Be("—");
    }

    [Fact]
    public void Format_MissingValueOnOneSide_IsNotComparable()
    {
        // Arrange
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "b");
        var (first, second) = ParticipantRatio.PairFor([MessagesRow], stats.UsersStatistics)!.Value;
        var row = new TableStatItem("Median", _ => "—", Magnitude: user => ReferenceEquals(user, first) ? 5 : null);

        // Act & Assert
        ParticipantRatio.Format(row, first, second).Should().Be("—");
    }

    [Theory]
    [InlineData(98, 21_072, "<0.01×")]
    [InlineData(21_072, 98, "215.02×")]
    [InlineData(17, 7, "2.43×")]
    [InlineData(0, 3, "0×")]
    [InlineData(3, 0, "∞×")]
    [InlineData(0, 0, "—")]
    public void Format_OfDurations_ShowsATinyRatioAsUnderAHundredth(double first, double second, string expected)
    {
        // Act & Assert
        RatioOf(DurationRow(first, second, minutes => $"{minutes}m")).Should().Be(expected);
    }

    [Theory]
    [InlineData(15, 0.4)]
    [InlineData(0.4, 15)]
    [InlineData(0, 1)]
    [InlineData(0.4, 0.2)]
    public void Format_OfADurationReadAsUnderASecond_IsNotComparable(double firstSeconds, double secondSeconds)
    {
        // Act & Assert
        RatioOf(DurationRow(firstSeconds, secondSeconds, seconds => ((TimeSpan?)TimeSpan.FromSeconds(seconds)).FormatTurnGap(toTheSecond: true)))
            .Should().Be("—");
    }

    [Fact]
    public void Format_OfADurationReadAsUnderAMinute_IsNotComparable()
    {
        // Act & Assert
        RatioOf(DurationRow(300, 0, seconds => ((TimeSpan?)TimeSpan.FromSeconds(seconds)).FormatTurnGap(toTheSecond: false)))
            .Should().Be("—");
    }

    [Fact]
    public void Format_OfOtherNumbers_ShowsATinyRatioAsUnderAHundredthToo()
    {
        // Act & Assert
        RatioOf(DurationRow(98, 21_072, count => $"{count}") with { IsDuration = false }).Should().Be("<0.01×");
    }

    [Fact]
    public void SharedRowsOfThePairTables_SayWhetherTheyAreDurations()
    {
        // Act & Assert
        TableStatItem.Duration("Call time", _ => 5).IsDuration.Should().BeTrue();
        PairStatRows.MedianTurnResponse(Analyses.Private().ResponseLatency, toTheSecond: true).IsDuration.Should().BeTrue();
        PairStatRows.Messages.IsDuration.Should().BeFalse();
    }

    private static TableStatItem DurationRow(double first, double second, Func<double, string> text)
    {
        double ValueOf(UserMessagesStatistics stats) => stats.MemberId == "a" ? first : second;
        return new TableStatItem("Response", stats => text(ValueOf(stats)), Magnitude: stats => ValueOf(stats), IsDuration: true);
    }

    private static string RatioOf(TableStatItem row)
    {
        var stats = Analyses.OneMessagePerAuthor(DialogKind.Private, "a", "b");
        var (first, second) = ParticipantRatio.PairFor([row], stats.UsersStatistics)!.Value;
        first.MemberId.Should().Be("a");
        return ParticipantRatio.Format(row, first, second);
    }

    [Fact]
    public void Of_NothingOnEitherSide_IsNotComparable()
    {
        // Act & Assert
        ParticipantRatio.Of(0, 0).Should().Be("—");
    }

    [Fact]
    public void Of_ZeroOnOneSide_StillDivides()
    {
        // Act & Assert
        ParticipantRatio.Of(0, 4).Should().Be("0×");
        ParticipantRatio.Of(4, 0).Should().Be("∞×");
    }

    [Theory]
    [InlineData(1, 500, "<0.01×")]
    [InlineData(1, 101, "<0.01×")]
    [InlineData(1, 100, "0.01×")]
    [InlineData(500, 1, "500.00×")]
    public void Of_ATinyRatio_ReadsUnderAHundredth(double numerator, double denominator, string expected)
    {
        // Act & Assert
        ParticipantRatio.Of(numerator, denominator).Should().Be(expected);
    }
}
