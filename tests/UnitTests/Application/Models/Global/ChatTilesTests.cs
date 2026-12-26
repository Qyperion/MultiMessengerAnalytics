using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Global;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models.Global;

public class ChatTilesTests
{
    private const string Color = "#13c2c2";

    [Fact]
    public void Tiles_HoldEveryChatWithMessages_TheBusiestFirst_WithItsShare()
    {
        // Arrange
        (string, string, int)[] chats = [("1", "Quiet", 10), ("2", "Empty", 0), ("3", "Busy", 70), ("4", "Middle", 20)];

        // Act
        var tiles = ChatTiles.Of(chats, Color).Tiles;

        // Assert
        tiles.Select(tile => (tile.DialogId, tile.Name, tile.Messages)).Should().Equal(("3", "Busy", 70), ("4", "Middle", 20), ("1", "Quiet", 10));
        tiles.Select(tile => tile.Share).Should().Equal(0.7, 0.2, 0.1);
    }

    [Fact]
    public void Tiles_AreNotFolded_HoweverManyChatsThereAre()
    {
        // Arrange
        var chats = Enumerable.Range(1, 150).Select(index => (index.ToString(CultureInfo.InvariantCulture), $"Chat {index}", index));

        // Act
        var tiles = ChatTiles.Of(chats, Color).Tiles;

        // Assert
        tiles.Should().HaveCount(150);
    }

    [Fact]
    public void TileColor_IsFullForTheBusiestChat_AndPalerByTheRootOfTheSizeForASmallerOne()
    {
        // Arrange
        (string, string, int)[] chats = [("1", "Busy", 10_000), ("2", "Quarter", 2_500), ("3", "One", 1)];

        // Act
        var tiles = ChatTiles.Of(chats, Color).Tiles;

        // Assert — a quarter of the size is half of the side: strength 0.25 + 0.75 / 2.
        tiles[0].Color.Should().Be(Color);
        tiles[1].Color.Should().Be("#6cd9d9");
        tiles[2].Color.Should().Be("#c2efef");
    }

    [Fact]
    public void TileColor_IsFull_ForChatsOfTheSameSize()
    {
        // Act
        var tiles = ChatTiles.Of([("1", "One", 1), ("2", "Another", 1)], Color).Tiles;

        // Assert
        tiles.Should().OnlyContain(tile => tile.Color == Color);
    }

    [Fact]
    public void Tiles_AreEmpty_WhenNoChatHasMessages()
    {
        // Act & Assert
        ChatTiles.Of([("1", "Empty", 0)], Color).Should().BeSameAs(ChatTiles.Empty);
    }

    [Fact]
    public void OfDialog_FindsTheClickedTile_ByTheIdOfItsNode()
    {
        // Arrange
        var tiles = ChatTiles.Of([("3", "Busy", 70), ("4", "Middle", 20)], Color);

        // Act
        var tile = tiles.OfDialog("4");

        // Assert
        tile!.Name.Should().Be("Middle");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("5")]
    public void OfDialog_IsNone_ForTheRootOrAChatTheTilesDoNotHold(string? dialogId)
    {
        // Arrange
        var tiles = ChatTiles.Of([("3", "Busy", 70), ("4", "Middle", 20)], Color);

        // Act & Assert
        tiles.OfDialog(dialogId).Should().BeNull();
    }
}
