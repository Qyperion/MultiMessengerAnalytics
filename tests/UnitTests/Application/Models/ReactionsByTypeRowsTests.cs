using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Engagement;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class ReactionsByTypeRowsTests
{
    [Fact]
    public void Build_FoldsTwoOrMoreUnreactedTypes_IntoOneClosingRow()
    {
        // Arrange
        var types = new[]
        {
            Reacted(MediaType.None, messages: 200, reactions: 30, top: "👍"),
            Reacted(MediaType.Photo, messages: 40, reactions: 5, top: "❤️"),
            Unreacted(MediaType.Sticker, messages: 12),
            Unreacted(MediaType.Gif, messages: 30),
            Unreacted(MediaType.Poll, messages: 1),
        };

        // Act
        var rows = ReactionsByTypeRows.Build(types);

        // Assert
        rows.Select(row => row.Name).Should().Equal("Text", "Photo", "Other types (3)");
        rows[0].TotalReactions.Should().Be(30);
        rows[0].TopReaction!.Emoji.Should().Be("👍");
        rows[0].Hint.Should().BeNull();

        var folded = rows[^1];
        folded.MessagesCount.Should().Be(43);
        folded.MessagesWithReactionsPercentage.Should().Be(0);
        folded.TotalReactions.Should().Be(0);
        folded.AverageReactionsPerMessage.Should().BeNull();
        folded.TopReaction.Should().BeNull();
        folded.Hint.Should().Be("GIF, Sticker, Poll", "the folded types read busiest first");
    }

    [Fact]
    public void Build_KeepsASingleUnreactedType_AsItsOwnRow()
    {
        // Arrange
        var types = new[]
        {
            Reacted(MediaType.None, messages: 200, reactions: 30, top: "👍"),
            Unreacted(MediaType.Sticker, messages: 12),
        };

        // Act
        var rows = ReactionsByTypeRows.Build(types);

        // Assert
        rows.Select(row => row.Name).Should().Equal("Text", "Sticker");
        rows[1].MessagesCount.Should().Be(12);
        rows[1].AverageReactionsPerMessage.Should().BeNull();
        rows[1].Hint.Should().BeNull();
    }

    [Fact]
    public void Build_WithoutAnyReaction_GivesNoRows()
    {
        // Arrange
        var types = new[] { Unreacted(MediaType.None, messages: 200), Unreacted(MediaType.Photo, messages: 40) };

        // Act & Assert
        ReactionsByTypeRows.Build(types).Should().BeEmpty();
        ReactionsByTypeRows.Build([]).Should().BeEmpty();
    }

    [Fact]
    public void Build_KeepsTheAnalysisOrder_OfTheReactedTypes()
    {
        // Arrange
        var types = new[]
        {
            Reacted(MediaType.Photo, messages: 10, reactions: 9, top: "🔥"),
            Reacted(MediaType.None, messages: 500, reactions: 4, top: "👍"),
            Reacted(MediaType.Video, messages: 3, reactions: 1, top: "😂"),
        };

        // Act & Assert
        ReactionsByTypeRows.Build(types).Select(row => row.Name).Should().Equal("Photo", "Text", "Video");
    }

    private static ReactionsByMessageType Reacted(MediaType type, int messages, int reactions, string top) => new()
    {
        MessageType = type,
        MessagesCount = messages,
        MessagesWithReactionsPercentage = (double)reactions / messages * 100,
        TotalReactions = reactions,
        AverageReactionsPerMessage = 1,
        TopReactions = [new ReactionCount { Emoji = top, Count = reactions }],
    };

    private static ReactionsByMessageType Unreacted(MediaType type, int messages) => new()
    {
        MessageType = type,
        MessagesCount = messages,
    };
}
