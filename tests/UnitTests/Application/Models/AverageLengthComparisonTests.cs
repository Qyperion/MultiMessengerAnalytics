using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Application.Utilities;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class AverageLengthComparisonTests
{
    [Fact]
    public void Note_NamesWhoWritesLonger_AndByWhatRatio()
    {
        // Arrange
        AverageLengthEntry[] entries = [new("Ann", "#1890ff", 48.4), new("Bob", "#52c41a", 118.2)];

        // Act
        var note = AverageLengthComparison.Note(entries);

        // Assert
        note.Should().Be($"Bob writes {NumberFormat.Times(118.2 / 48.4)} longer messages");
    }

    [Fact]
    public void Note_CallsNearlyEqualAveragesTheSame()
    {
        // Arrange
        AverageLengthEntry[] entries = [new("Ann", "#1890ff", 50), new("Bob", "#52c41a", 51)];

        // Act
        var note = AverageLengthComparison.Note(entries);

        // Assert
        note.Should().Be("Both write messages of about the same length");
    }

    [Fact]
    public void Note_CallsAveragesUnderOnePointOneTimesApartTheSame_AsTheTakeawayDoes()
    {
        // Arrange
        AverageLengthEntry[] entries = [new("Ann", "#1890ff", 100), new("Bob", "#52c41a", 107)];

        // Act
        var note = AverageLengthComparison.Note(entries);

        // Assert
        note.Should().Be("Both write messages of about the same length");
    }

    [Fact]
    public void Note_NamesTheRatio_FromOnePointOneTimes()
    {
        // Arrange
        AverageLengthEntry[] entries = [new("Ann", "#1890ff", 100), new("Bob", "#52c41a", 110)];

        // Act
        var note = AverageLengthComparison.Note(entries);

        // Assert
        note.Should().Be($"Bob writes {NumberFormat.Times(1.1)} longer messages");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void Note_IsAbsent_UnlessExactlyTwoParticipants(int participants)
    {
        // Arrange
        var entries = Enumerable.Range(0, participants)
            .Select(index => new AverageLengthEntry($"User {index}", "#1890ff", 40 + index))
            .ToList();

        // Act
        var note = AverageLengthComparison.Note(entries);

        // Assert
        note.Should().BeNull();
    }

    [Fact]
    public void Note_IsAbsent_WhenOneSideWroteNoText()
    {
        // Arrange
        AverageLengthEntry[] entries = [new("Ann", "#1890ff", null), new("Bob", "#52c41a", 80)];

        // Act
        var note = AverageLengthComparison.Note(entries);

        // Assert
        note.Should().BeNull("a side without text has no length to compare");
    }

    [Fact]
    public void Longest_IsTheScaleOfTheBars_AndZeroWithoutParticipants()
    {
        // Arrange
        AverageLengthEntry[] entries = [new("Ann", "#1890ff", 48.4), new("Bob", "#52c41a", 118.2)];

        // Act & Assert
        AverageLengthComparison.Longest(entries).Should().Be(118.2);
        AverageLengthComparison.Longest([]).Should().Be(0);
    }

    [Fact]
    public void Longest_LeavesOutASideWithoutText()
    {
        // Arrange
        AverageLengthEntry[] entries = [new("Ann", "#1890ff", 48.4), new("Bob", "#52c41a", null)];

        // Act & Assert
        AverageLengthComparison.Longest(entries).Should().Be(48.4);
    }
}
