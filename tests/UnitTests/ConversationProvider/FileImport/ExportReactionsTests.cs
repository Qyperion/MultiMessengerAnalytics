using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.FileImport;

public class ExportReactionsTests
{
    [Fact]
    public void Grouped_CountsByEmojiInTheOrderEachFirstComes_NamingEachReactorOnce()
    {
        // Arrange
        (string Emoji, string Reactor)[] reactions = [("😂", "1"), ("❤️", "2"), ("❤", "1"), ("😂", "1"), ("❤️", "3")];

        // Act
        var grouped = ExportReactions.Grouped(reactions, reaction => reaction.Emoji, reaction => reaction.Reactor);

        // Assert
        grouped.Select(reaction => (reaction.Emoji, reaction.Count, string.Join(",", reaction.ReactorUserIds ?? [])))
            .Should().Equal(("😂", 2, "1"), ("❤", 3, "2,1,3"));
    }

    [Fact]
    public void Grouped_AReactionWithNoEmoji_IsNone_AndItsReactorIsNotAskedFor()
    {
        // Arrange
        (string Emoji, string Reactor)[] reactions = [("", "1"), ("\uFE0F", "2"), ("👍", "3")];
        var asked = new List<string>();

        // Act
        var grouped = ExportReactions.Grouped(reactions, reaction => reaction.Emoji, reaction =>
        {
            asked.Add(reaction.Reactor);
            return reaction.Reactor;
        });

        // Assert
        grouped.Should().ContainSingle().Which.Emoji.Should().Be("👍");
        asked.Should().Equal("3");
    }
}
