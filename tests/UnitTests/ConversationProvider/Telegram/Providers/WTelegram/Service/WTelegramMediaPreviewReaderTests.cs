using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Service;

public class WTelegramMediaPreviewReaderTests
{
    private static readonly DtoInputPeer Person = new() { Id = "6", AccessHash = "60", PeerType = DtoInputPeerType.User };
    private static readonly byte[] File = [1, 2, 3, 4];

    [Fact]
    public async Task GetPreview_OfAPhoto_IsItsLargestCopyThatFits()
    {
        // Arrange
        await using var client = new FileServingClient(
            new MessageMediaPhoto { photo = new Photo { id = 5, sizes = [Copy("s", 90), Copy("m", 320), Copy("y", 1280)] } }, File);

        // Act
        var preview = await PreviewAsync(client);

        // Assert
        preview.Should().Equal(File);
        client.Downloaded.Should().Equal("m");
    }

    [Fact]
    public async Task GetPreview_OfAVideo_IsItsThumbnail()
    {
        // Arrange
        await using var client = new FileServingClient(
            new MessageMediaDocument { document = new Document { id = 5, mime_type = "video/mp4", size = 9_000, thumbs = [Copy("m", 200)] } }, File);

        // Act
        var preview = await PreviewAsync(client);

        // Assert
        preview.Should().Equal(File);
        client.Downloaded.Should().Equal("m");
    }

    public static TheoryData<MessageMedia?> WithoutAPreview =>
    [
        (MessageMedia?)null,
        new MessageMediaGeo(),
        new MessageMediaPhoto { photo = new Photo { id = 5, sizes = [Copy("y", 1280)] } },
        new MessageMediaDocument { document = new Document { id = 5, mime_type = "audio/ogg", size = 9_000 } },
    ];

    [Theory]
    [MemberData(nameof(WithoutAPreview), DisableDiscoveryEnumeration = true)]
    public async Task GetPreview_NothingSmallToShow_DownloadsNothing(MessageMedia? media)
    {
        // Arrange
        await using var client = new FileServingClient(media, File);

        // Act
        var preview = await PreviewAsync(client);

        // Assert
        preview.Should().BeNull();
        client.Downloaded.Should().BeEmpty();
    }

    private static async Task<byte[]?> PreviewAsync(OfflineTelegramClient client)
    {
        using var apiClient = new WTelegramApiClient(client);
        return await apiClient.GetMediaPreviewBytes(Person, "31", TestContext.Current.CancellationToken);
    }

    private static PhotoSize Copy(string type, int side) => new() { type = type, w = side, h = side / 2, size = File.Length };
}
