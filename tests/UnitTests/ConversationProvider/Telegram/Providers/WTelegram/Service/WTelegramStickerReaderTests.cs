using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

using TL;
using TL.Methods;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Service;

public class WTelegramStickerReaderTests
{
    private const string Animated = "application/x-tgsticker";
    private const string Static = "image/webp";

    private static readonly DtoInputPeer Person = new() { Id = "6", AccessHash = "60", PeerType = DtoInputPeerType.User };
    private static readonly byte[] File = [1, 2, 3, 4];

    [Fact]
    public async Task GetPreview_ThumbnailThatCameWithTheMessage_IsTakenWithoutADownload()
    {
        // Arrange
        await using var client = Telegram(Sticker(Animated, new PhotoCachedSize { type = "s", w = 100, h = 100, bytes = [9] }));

        // Act
        var preview = await PreviewAsync(client);

        // Assert
        preview.Should().Equal(9);
        client.Asked.Should().Equal(nameof(Messages_GetMessages));
    }

    [Fact]
    public async Task GetPreview_DownloadsTheLargestThumbnailThatFits()
    {
        // Arrange
        await using var client = Telegram(Sticker(Animated, Thumbnail("s", 100), Thumbnail("m", 320), Thumbnail("x", 512)));

        // Act
        var preview = await PreviewAsync(client);

        // Assert
        preview.Should().Equal(File);
        client.Downloaded.Should().Equal("m");
    }

    [Fact]
    public async Task GetPreview_StaticStickerWithoutAThumbnail_IsItsOwnPreview()
    {
        // Arrange
        await using var client = Telegram(Sticker(Static));

        // Act
        var preview = await PreviewAsync(client);

        // Assert
        preview.Should().Equal(File);
        client.Downloaded.Should().Equal(string.Empty);
    }

    [Fact]
    public async Task GetPreview_AnimatedStickerWithoutAThumbnail_HasNone()
    {
        // Arrange
        await using var client = Telegram(Sticker(Animated));

        // Act
        var preview = await PreviewAsync(client);

        // Assert
        preview.Should().BeNull("a browser draws no such file");
        client.Downloaded.Should().BeEmpty();
    }

    [Fact]
    public async Task GetPreview_MessageWithoutASticker_HasNone()
    {
        // Arrange
        await using var client = Telegram(media: null);

        // Act
        var preview = await PreviewAsync(client);

        // Assert
        preview.Should().BeNull();
    }

    [Fact]
    public async Task GetStickerSetTitle_IsTheTitleOfThePackAskedFor()
    {
        // Arrange
        InputStickerSet? asked = null;
        await using var client = new OfflineTelegramClient(query =>
        {
            asked = (query as Messages_GetStickerSet)?.stickerset;
            return new Messages_StickerSet { set = new StickerSet { title = "Trail foxes" } };
        });
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var title = await apiClient.GetStickerSetTitle(setId: 11, accessHash: 12, TestContext.Current.CancellationToken);

        // Assert
        title.Should().Be("Trail foxes");
        asked.Should().BeEquivalentTo(new InputStickerSetID { id = 11, access_hash = 12 });
    }

    private static async Task<byte[]?> PreviewAsync(OfflineTelegramClient client)
    {
        using var apiClient = new WTelegramApiClient(client);
        return await apiClient.GetStickerPreviewBytes(Person, "31", TestContext.Current.CancellationToken);
    }

    private static MessageMediaDocument Sticker(string mimeType, params PhotoSizeBase[] thumbnails) =>
        new() { document = new Document { id = 5, mime_type = mimeType, size = File.Length, thumbs = thumbnails } };

    private static PhotoSize Thumbnail(string type, int side) => new() { type = type, w = side, h = side, size = File.Length };

    private static FileServingClient Telegram(MessageMedia? media) => new(media, File);
}
