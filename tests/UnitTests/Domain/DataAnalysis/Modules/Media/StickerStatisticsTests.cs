using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Modules.Media;

public sealed class StickerStatisticsTests
{
    private const long Pandas = 100;
    private const long Cats = 200;

    private static readonly DateTime Start = new(2024, 3, 1, 12, 0, 0);

    private int _nextId;

    private Message Sticker(long? stickerId, long? setId = null, bool forwarded = false, int minute = 0) => new()
    {
        MessageId = (++_nextId).ToString(CultureInfo.InvariantCulture),
        FromId = "u1",
        Date = Start.AddMinutes(minute),
        IsForwarded = forwarded,
        Media = new MultiMessengerAnalytics.Domain.Models.Media
        {
            Type = MediaType.Sticker,
            StickerAltEmoji = "🙂",
            StickerId = stickerId,
            StickerSetId = setId,
            StickerSetAccessHash = setId * 7,
        },
    };

    private Message Text() => new()
    {
        MessageId = (++_nextId).ToString(CultureInfo.InvariantCulture),
        FromId = "u1",
        Date = Start,
        Text = "hello",
    };

    [Fact]
    public void NoMessages_HaveNoStickersAndNoShare()
    {
        // Act
        var stickers = new StickerStatistics([]);

        // Assert
        stickers.HasStickers.Should().BeFalse();
        stickers.Share.Should().BeNull();
        stickers.TopStickers.Should().BeEmpty();
        stickers.Packs.Should().BeEmpty();
    }

    [Fact]
    public void OnlyStickersWhoseIdTheSourceTells_AreCounted()
    {
        // Arrange
        Message[] messages = [Sticker(1, Pandas), Sticker(stickerId: null), Text(), Text()];

        // Act
        var stickers = new StickerStatistics(messages);

        // Assert
        stickers.StickersCount.Should().Be(1);
        stickers.MessagesCount.Should().Be(4);
        stickers.Share.Should().Be(0.25);
        stickers.DistinctStickers.Should().Be(1);
    }

    [Fact]
    public void AForwardedSticker_IsLeftOut()
    {
        // Arrange
        Message[] messages = [Sticker(1, Pandas), Sticker(1, Pandas, forwarded: true), Sticker(2, Cats, forwarded: true)];

        // Act
        var stickers = new StickerStatistics(messages);

        // Assert
        stickers.StickersCount.Should().Be(1);
        stickers.DistinctStickers.Should().Be(1);
        stickers.Packs.Should().ContainSingle().Which.SetId.Should().Be(Pandas);
        stickers.UsesOfPack(Cats).Should().Be(0);
    }

    [Fact]
    public void TopStickers_AreTheMostSent_TheSmallerIdFirstOfATie_AndNoMoreThanTheLimit()
    {
        // Arrange — sticker 7 three times, 1…6 once each.
        List<Message> messages = [Sticker(7), Sticker(7), Sticker(7)];
        messages.AddRange(Enumerable.Range(1, 6).Reverse().Select(id => Sticker(id)));

        // Act
        var stickers = new StickerStatistics(messages);

        // Assert
        stickers.TopStickers.Should().HaveCount(StickerStatistics.TopStickersCount);
        stickers.TopStickers.Select(sticker => sticker.StickerId).Should().Equal(7, 1, 2, 3, 4);
        stickers.TopStickers[0].Count.Should().Be(3);
    }

    [Fact]
    public void ASticker_NamesTheNewestMessageThatHoldsIt()
    {
        // Arrange
        var early = Sticker(1, Pandas, minute: 0);
        var late = Sticker(1, Pandas, minute: 30);
        var middle = Sticker(1, Pandas, minute: 10);

        // Act
        var stickers = new StickerStatistics([early, late, middle]);

        // Assert
        stickers.TopStickers.Should().ContainSingle().Which.LatestMessageId.Should().Be(late.MessageId);
    }

    [Fact]
    public void Packs_CountTheirStickers_AndTakeTheMostSentOneAsTheCover()
    {
        // Arrange — Pandas: sticker 2 twice, sticker 1 once; Cats: stickers 5 and 4 once each; one sticker of no pack.
        Message[] messages =
        [
            Sticker(1, Pandas), Sticker(2, Pandas), Sticker(2, Pandas),
            Sticker(5, Cats), Sticker(4, Cats),
            Sticker(9),
        ];

        // Act
        var stickers = new StickerStatistics(messages);

        // Assert
        stickers.DistinctPacks.Should().Be(2);
        stickers.Packs.Select(pack => (pack.SetId, pack.Count, pack.DistinctStickers, pack.Cover.StickerId))
            .Should().Equal((Pandas, 3, 2, 2L), (Cats, 2, 2, 4L));
        stickers.Packs[0].AccessHash.Should().Be(Pandas * 7);
        stickers.UsesOfPack(Pandas).Should().Be(3);
        stickers.StickersCount.Should().Be(6);
    }

    [Fact]
    public void TopPacks_AreTheFirstOfEveryPack()
    {
        // Arrange — seven packs, pack N sent N times.
        var messages = Enumerable.Range(1, 7)
            .SelectMany(pack => Enumerable.Repeat(pack, pack))
            .Select(pack => Sticker(pack * 10, setId: pack))
            .ToList();

        // Act
        var stickers = new StickerStatistics(messages);

        // Assert
        stickers.Packs.Should().HaveCount(7);
        stickers.TopPacks.Select(pack => pack.SetId).Should().Equal(7, 6, 5, 4, 3);
    }
}
