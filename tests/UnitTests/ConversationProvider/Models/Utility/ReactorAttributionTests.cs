using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Models.Utility;

public class ReactorAttributionTests
{
    [Fact]
    public void Assign_MatchesCustomAndStandardEmojiSeparately_EvenWhenTheKeyCollides()
    {
        // A standard emoji whose emoticon equals a custom emoji's document id must not cross-attribute.

        // Arrange
        var reactions = new List<DtoReaction>
        {
            new() { Emoji = "5", Count = 1, IsCustomEmoji = false },
            new() { Emoji = "5", Count = 1, IsCustomEmoji = true },
        };
        var reactors = new List<DtoMessageReactor>
        {
            new(Emoji: "5", IsCustomEmoji: false, UserId: "7"),
            new(Emoji: "5", IsCustomEmoji: true, UserId: "9"),
        };

        // Act
        ReactorAttribution.Assign(reactions, reactors);

        // Assert
        reactions[0].ReactorUserIds.Should().Equal("7");
        reactions[1].ReactorUserIds.Should().Equal("9");
    }

    [Fact]
    public void Assign_DeduplicatesReactorsWithinAnEmojiBucket()
    {
        // Arrange
        var reactions = new List<DtoReaction> { new() { Emoji = "👍", Count = 1 } };
        var reactors = new List<DtoMessageReactor>
        {
            new(Emoji: "👍", IsCustomEmoji: false, UserId: "7"),
            new(Emoji: "👍", IsCustomEmoji: false, UserId: "7"),
        };

        // Act
        ReactorAttribution.Assign(reactions, reactors);

        // Assert
        reactions[0].ReactorUserIds.Should().Equal("7");
    }

    [Fact]
    public void Assign_ReactionWithNoMatchingReactor_GetsEmptyList()
    {
        // Arrange
        var reactions = new List<DtoReaction> { new() { Emoji = "🔥", Count = 1 } };

        // Act
        ReactorAttribution.Assign(reactions, [new DtoMessageReactor("👍", false, "7")]);

        // Assert
        reactions[0].ReactorUserIds.Should().BeEmpty();
    }
}
