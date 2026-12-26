using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Telegram;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Models;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Service;

using TL;
using TL.Methods;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Service;

public class WTelegramPhotoDownloaderTests
{
    private const long PhotoId = 7;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GetChatPhoto_TroubleAtTelegramItself_IsNoAnswerAboutThePhoto()
    {
        // Act
        var act = () => PhotoAfterAsync(new RpcException(500, "RPC_CALL_FAIL"));

        // Assert
        await act.Should().ThrowAsync<TransientProviderException>("the thumbnail would stay in the cache for good");
    }

    [Theory]
    [InlineData(400, "LOCATION_INVALID")]
    [InlineData(404, "Auth key not found")]
    public async Task GetChatPhoto_TelegramDoesNotGiveIt_FallsBackToTheThumbnail(int code, string answer)
    {
        // Act
        var photo = await PhotoAfterAsync(new RpcException(code, answer));

        // Assert
        photo.Should().NotBeEmpty();
    }

    [Fact]
    public async Task GetUserPhoto_IsTheirProfilePhotoAsTelegramServesIt()
    {
        // Arrange
        await using var client = new PhotoServer();
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var photo = await apiClient.GetPhotoBytes(UserWithPhoto(), Cancellation);

        // Assert
        photo.Should().Equal(PhotoServer.File);
        client.Downloaded.Should().BeEquivalentTo([new InputPeerPhotoFileLocation { peer = new InputPeerUser(5, 50), photo_id = PhotoId }]);
    }

    [Fact]
    public async Task GetUserPhoto_OfSomeoneWithoutOne_AsksNothing()
    {
        // Arrange
        await using var client = new PhotoServer();
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var photo = await apiClient.GetPhotoBytes(new DtoUser { Id = "5" }, Cancellation);

        // Assert
        photo.Should().BeNull();
        client.Asked.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUserPhoto_WhileTelegramAsksToWait_WaitsAndTriesAgain()
    {
        // Arrange
        await using var client = new PhotoServer(new RpcException(420, "FLOOD_WAIT_X", 1));
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var photo = await apiClient.GetPhotoBytes(UserWithPhoto(), Cancellation);

        // Assert
        photo.Should().Equal(PhotoServer.File);
        client.Downloaded.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetUserPhoto_AfterTheSignInWasRevoked_SaysSo_InsteadOfAThumbnail()
    {
        // Arrange
        await using var client = new PhotoServer(new RpcException(401, "AUTH_KEY_UNREGISTERED"));
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var act = () => apiClient.GetPhotoBytes(UserWithPhoto(), Cancellation);

        // Assert
        await act.Should().ThrowAsync<RpcException>();
    }

    [Fact]
    public async Task GetChatPhoto_OfAListFromTheCache_LooksThePhotoUp_AndOnlyOnce()
    {
        // Arrange
        await using var client = new PhotoServer();
        using var apiClient = new WTelegramApiClient(client);
        var chat = new DtoChat { Id = "42" };

        // Act
        var first = await apiClient.GetChatPhotoBytes(chat, Cancellation);
        var second = await apiClient.GetChatPhotoBytes(chat, Cancellation);

        // Assert
        first.Should().Equal(PhotoServer.File);
        second.Should().Equal(PhotoServer.File);
        client.Asked.Should().Equal(nameof(Messages_GetFullChat), nameof(Upload_GetFile), nameof(Upload_GetFile));
        client.Downloaded.Should().AllBeEquivalentTo(new InputPeerPhotoFileLocation { peer = new InputPeerChat(42), photo_id = PhotoId });
    }

    [Fact]
    public async Task GetChatPhoto_OfASupergroup_IsAskedForAsAChannels()
    {
        // Arrange
        await using var client = new PhotoServer();
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var photo = await apiClient.GetChatPhotoBytes(new DtoChat { Id = "9000", AccessHash = "1" }, Cancellation);

        // Assert
        photo.Should().Equal(PhotoServer.File);
        client.Asked.Should().Equal(nameof(Channels_GetFullChannel), nameof(Upload_GetFile));
        client.Downloaded.Should().BeEquivalentTo([new InputPeerPhotoFileLocation { peer = new InputPeerChannel(9_000, 1), photo_id = PhotoId }]);
    }

    [Fact]
    public async Task GetChannelPhoto_TakesTheOneListedWithTheChannel()
    {
        // Arrange
        await using var client = new PhotoServer();
        using var apiClient = new WTelegramApiClient(client);
        var listed = new DtoPhoto { PhotoLocation = new WTelegramChatPhotoLocation(new ChatPhoto { photo_id = 8 }) };

        // Act
        var photo = await apiClient.GetChannelPhotoBytes(new DtoChannel { Id = "9000", AccessHash = "1", Photo = listed }, Cancellation);

        // Assert
        photo.Should().Equal(PhotoServer.File);
        client.Downloaded.Should().BeEquivalentTo([new InputPeerPhotoFileLocation { peer = new InputPeerChannel(9_000, 1), photo_id = 8 }]);
    }

    [Fact]
    public async Task GetPhoto_OfAChatThatHasNone_IsNone()
    {
        // Arrange
        await using var client = new PhotoServer(hasPhotos: false);
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var ofGroup = await apiClient.GetChatPhotoBytes(new DtoChat { Id = "42" }, Cancellation);
        var ofChannel = await apiClient.GetChannelPhotoBytes(new DtoChannel { Id = "9000", AccessHash = "1" }, Cancellation);

        // Assert
        ofGroup.Should().BeNull();
        ofChannel.Should().BeNull();
        client.Downloaded.Should().BeEmpty();
    }

    [Fact]
    public async Task GetPhoto_OfAChatWhoseIdsAreNotTelegrams_AsksNothing()
    {
        // Arrange
        await using var client = new PhotoServer();
        using var apiClient = new WTelegramApiClient(client);

        // Act
        var ofGroup = await apiClient.GetChatPhotoBytes(new DtoChat { Id = "group" }, Cancellation);
        var ofChannel = await apiClient.GetChannelPhotoBytes(new DtoChannel { Id = "channel", AccessHash = "1" }, Cancellation);
        var ofChannelWithoutAHash = await apiClient.GetChannelPhotoBytes(new DtoChannel { Id = "9000", AccessHash = "hash" }, Cancellation);

        // Assert
        new[] { ofGroup, ofChannel, ofChannelWithoutAHash }.Should().AllSatisfy(photo => photo.Should().BeNull());
        client.Asked.Should().BeEmpty();
    }

    private static DtoUser UserWithPhoto() => new()
    {
        Id = "5",
        Photo = new DtoPhoto { PhotoLocation = new WTelegramPhotoLocation(new UserProfilePhoto { photo_id = PhotoId }, userId: 5, accessHash: 50) },
    };

    private static async Task<byte[]> PhotoAfterAsync(RpcException answer)
    {
        await using var client = new OfflineTelegramClient(_ => answer);
        using var provider = new TelegramDataProvider(new WTelegramApiClient(client));
        var photo = new ChatPhoto { photo_id = 7, stripped_thumb = [1, 10, 10, 0, 0, 0] };
        return await provider.GetChatPhoto(
            new DtoChat { Id = "42", Photo = new DtoPhoto { PhotoLocation = new WTelegramChatPhotoLocation(photo) } },
            Cancellation);
    }

    /// <summary>Telegram that serves the same picture for every photo, after the refusals it starts with.</summary>
    private sealed class PhotoServer(params Exception[] refusals) : OfflineTelegramClient(_ => null)
    {
        private readonly Queue<Exception> _refusals = new(refusals);
        private readonly bool _hasPhotos = true;

        public PhotoServer(bool hasPhotos)
            : this() => _hasPhotos = hasPhotos;

        public static byte[] File { get; } = [1, 2, 3, 4];

        public List<InputFileLocationBase> Downloaded { get; } = [];

        private ChatPhoto? Photo => _hasPhotos ? new ChatPhoto { photo_id = PhotoId } : null;

        protected override object Answer(object query)
        {
            switch (query)
            {
                case Messages_GetFullChat { chat_id: var id }:
                    return FullChat(new ChatFull { id = id }, new Chat { id = id, photo = Photo });
                case Channels_GetFullChannel { channel: InputChannel { channel_id: var id } }:
                    return FullChat(new ChannelFull { id = id }, new Channel { id = id, photo = Photo });
                case Upload_GetFile { location: var location }:
                    Downloaded.Add(location);
                    return _refusals.TryDequeue(out var refusal) ? refusal : new Upload_File { type = Storage_FileType.jpeg, bytes = File };
                default:
                    return new RpcException(400, "NOT_EXPECTED");
            }
        }

        private static Messages_ChatFull FullChat(ChatFullBase details, ChatBase chat) =>
            new() { full_chat = details, chats = new Dictionary<long, ChatBase> { [chat.ID] = chat }, users = [] };
    }
}
