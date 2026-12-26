using AwesomeAssertions;

using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;
using MultiMessengerAnalytics.Domain.DataAnalysis.Global;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Domain.DataAnalysis.Global;

public class OwnerStickerPacksTests
{
    private const string OwnerId = "me";
    private const long Pandas = 100;
    private const long Cats = 200;

    private static readonly List<User> People = [new() { Id = OwnerId, FirstName = "Me" }, new() { Id = "u2", FirstName = "Bob" }];

    private static List<Message> Stickers(params (string From, long StickerId, long SetId)[] sent) => sent
        .Select((sticker, index) => new Message
        {
            MessageId = (index + 1).ToString(CultureInfo.InvariantCulture),
            FromId = sticker.From,
            Date = new DateTime(2024, 3, 1, 9, 0, 0).AddMinutes(index),
            Media = new MultiMessengerAnalytics.Domain.Models.Media
            {
                Type = MediaType.Sticker,
                StickerAltEmoji = "🙂",
                StickerId = sticker.StickerId,
                StickerSetId = sticker.SetId,
                StickerSetAccessHash = sticker.SetId + 1,
            },
        })
        .ToList();

    private static ChatSummary Chat(string id, DialogKind kind, params (long SetId, int Count)[] packs) =>
        Summaries.Chat(id, kind: kind) with
        {
            OwnerStickerPacks =
            [
                .. packs.Select(pack => new ChatSummaryStickerPack
                {
                    SetId = pack.SetId,
                    AccessHash = pack.SetId + 1,
                    Count = pack.Count,
                    CoverStickerId = pack.SetId * 10,
                    CoverMessageId = $"{id}-{pack.SetId}",
                }),
            ],
        };

    [Fact]
    public void ASummary_KeepsOnlyTheOwnersPacks_WithTheirCovers()
    {
        // Arrange — the owner: Pandas twice (sticker 2 twice) and Cats once; Bob: Cats three times.
        var messages = Stickers((OwnerId, 2, Pandas), (OwnerId, 2, Pandas), (OwnerId, 5, Cats), ("u2", 5, Cats), ("u2", 6, Cats), ("u2", 6, Cats));
        var analysis = Analyses.PrivateChat("p", "Private", messages, People);

        // Act
        var summary = Summaries.Of(analysis, OwnerId);

        // Assert
        summary.OwnerStickerPacks.Should().BeEquivalentTo(
            [
                new ChatSummaryStickerPack { SetId = Pandas, AccessHash = Pandas + 1, Count = 2, CoverStickerId = 2, CoverAltEmoji = "🙂", CoverMessageId = "2" },
                new ChatSummaryStickerPack { SetId = Cats, AccessHash = Cats + 1, Count = 1, CoverStickerId = 5, CoverAltEmoji = "🙂", CoverMessageId = "3" },
            ],
            options => options.WithStrictOrdering());
    }

    [Fact]
    public void ASummary_OfASourceThatDoesNotTellStickerPacks_KeepsNone()
    {
        // Arrange
        var messages = Stickers((OwnerId, 2, Pandas));
        var analysis = new DialogAnalysisResult(
            "p", "Private", messages, People, new StatisticsConfiguration { KnownData = SourceData.All & ~SourceData.StickerPacks }, DialogKind.Private);

        // Act
        var summary = Summaries.Of(analysis, OwnerId);

        // Assert
        summary.OwnerStickerPacks.Should().BeEmpty();
    }

    [Fact]
    public void Of_KeepsNoMoreThanTheMostSentPacksOfAChat()
    {
        // Arrange — pack N sent N times, more packs than a summary keeps.
        int packs = OwnerStickerPacks.MaxPacksPerChat + 3;
        var messages = Stickers([.. Enumerable.Range(1, packs).SelectMany(pack => Enumerable.Repeat((OwnerId, (long)pack * 10, (long)pack), pack))]);

        // Act
        var kept = OwnerStickerPacks.Of(new StickerStatistics(messages));

        // Assert
        kept.Should().HaveCount(OwnerStickerPacks.MaxPacksPerChat);
        kept[0].SetId.Should().Be(packs);
        kept[^1].SetId.Should().Be(4);
    }

    [Fact]
    public void Packs_AddUpAcrossChatsOfBothKinds_AndNameTheChatEachIsSentToMost()
    {
        // Arrange
        ChatSummary[] chats =
        [
            Chat("a", DialogKind.Private, (Pandas, 5), (Cats, 1)),
            Chat("b", DialogKind.Group, (Pandas, 7)),
            Chat("c", DialogKind.Private, (Cats, 1)),
            Chat("d", DialogKind.Private),
        ];

        // Act
        var packs = new OwnerStickerPacks(chats);

        // Assert
        packs.StickersCount.Should().Be(14);
        packs.Packs.Select(pack => (pack.SetId, pack.Stickers, pack.Chats, pack.TopChat, pack.TopChatStickers)).Should().Equal(
            (Pandas, 12, 2, new ContentChat(DialogKind.Group, "b"), 7),
            (Cats, 2, 2, new ContentChat(DialogKind.Private, "a"), 1));
        packs.Packs[0].Cover.CoverMessageId.Should().Be("b-100", "the cover is read from the chat the pack is sent to most");
        packs.Packs[0].AccessHash.Should().Be(Pandas + 1);
    }

    [Fact]
    public void NoChatWithAPack_GivesNoPacks()
    {
        // Act
        var packs = new OwnerStickerPacks([Chat("a", DialogKind.Private)]);

        // Assert
        packs.Packs.Should().BeEmpty();
        packs.StickersCount.Should().Be(0);
    }
}
