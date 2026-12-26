using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Text;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Text;

public class ExclusiveWordsTests
{
    [Fact]
    public void AWordAnyOtherMemberUsedOnce_IsNoOnesOwn_AndARareOrShortOneIsNoneEither()
    {
        // Arrange
        var group = Group(
            ("a", "alpha shared ok", 5),
            ("b", "shared", 5),
            ("c", "alpha", 1),
            ("a", "solo", 5),
            ("a", "rare", 4));

        // Act
        var own = ExclusiveWords.Of(Member(group, "a"), [Member(group, "b"), Member(group, "c")], showCommonWords: true, group.CommonWords);

        // Assert
        own.Select(word => word.Word).Should().Equal("solo");
        own.Single().Count.Should().Be(5);
    }

    [Fact]
    public void AWordAnotherMemberUsedOnce_BeyondTheirTopWords_IsNotOwn()
    {
        // Arrange
        string vocabulary = string.Join(' ', Enumerable.Range(0, StatisticsConstants.Words.MaxTopItems).Select(index => $"w{index:D4}"));
        var group = Group(("b", vocabulary, 2), ("b", "alpha", 1), ("a", "alpha", 5));

        // Act
        var own = ExclusiveWords.Of(Member(group, "a"), [Member(group, "b")], showCommonWords: true, group.CommonWords);

        // Assert
        Member(group, "b").WordsStatistics.WordsCounts.Should().NotContain(word => word.Word == "alpha");
        own.Should().BeEmpty();
    }

    [Fact]
    public void TheMostUsedComeFirst()
    {
        // Arrange
        var group = Group(("a", "seldom often", 5), ("a", "often", 3), ("b", "other", 5));

        // Act
        var own = ExclusiveWords.Of(Member(group, "a"), [Member(group, "b")], showCommonWords: true, group.CommonWords);

        // Assert
        own.Select(word => word.Word).Should().Equal("often", "seldom");
    }

    private static DialogAnalysisResult Group(params (string Author, string Text, int Times)[] lines)
    {
        var start = new DateTime(2024, 3, 1, 10, 0, 0);
        var messages = lines
            .SelectMany(line => Enumerable.Repeat(line, line.Times))
            .Select((line, index) => TestMessages.Text($"m{index}", line.Author, start.AddMinutes(index), line.Text))
            .ToList();
        List<User> users = [new() { Id = "a", FirstName = "Ann" }, new() { Id = "b", FirstName = "Bob" }, new() { Id = "c", FirstName = "Cy" }];
        return new DialogAnalysisResult("g", "Group", messages, users, new StatisticsConfiguration(), DialogKind.Group);
    }

    private static UserMessagesStatistics Member(DialogAnalysisResult group, string memberId) =>
        group.ParticipantsStatistics.Single(statistics => statistics.MemberId == memberId);
}
