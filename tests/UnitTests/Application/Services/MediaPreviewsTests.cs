using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class MediaPreviewsTests
{
    private const string SharedId = "10";

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46, 1, 2, 3];
    private static readonly MessagePlace InPrivateChat = new(ConversationKind.Private, SharedId, "55");

    private readonly FakeDataProvider _provider = new() { MediaPreviewHandler = (_, _) => Jpeg };
    private readonly FakeCacheService _cache = new();

    private MediaPreviews Previews(UserSettings settings = UserSettings.CacheEverything) => new(AppState(settings));

    private ScopedAppState AppState(UserSettings settings = UserSettings.CacheEverything)
    {
        var appState = new ScopedAppState
        {
            Settings = settings,
            Dialogs = [new DtoDialog { Id = SharedId, Recipient = new DtoUser { Id = SharedId, AccessHash = "777" } }],
            Chats = [new DtoChat { Id = SharedId, Title = "Group" }],
            Channels = [new DtoChannel { Id = SharedId, Title = "Channel", AccessHash = "777" }],
        };
        appState.Services.DataProvider = _provider;
        appState.Services.CacheService = _cache;
        return appState;
    }

    [Fact]
    public async Task PictureOf_AsksTheProviderOncePerMessage()
    {
        // Arrange
        var previews = Previews();

        // Act
        var first = await previews.PictureOf(InPrivateChat);
        var again = await previews.PictureOf(InPrivateChat);
        await previews.PictureOf(InPrivateChat with { MessageId = "56" });

        // Assert
        first.Should().StartWith("data:image/jpeg;base64,");
        again.Should().Be(first);
        _provider.MediaPreviewCalls.Select(call => call.MessageId).Should().Equal("55", "56");
    }

    [Fact]
    public async Task PictureOf_ReadsTheMessageFromTheConversationOfItsKind()
    {
        // Arrange — a private chat, a group and a channel share the raw id.
        var previews = Previews();

        // Act
        await previews.PictureOf(InPrivateChat);
        await previews.PictureOf(InPrivateChat with { Kind = ConversationKind.Group });
        await previews.PictureOf(InPrivateChat with { Kind = ConversationKind.Channel });

        // Assert
        _provider.MediaPreviewCalls.Select(call => call.Peer.PeerType)
            .Should().Equal(DtoInputPeerType.User, DtoInputPeerType.Chat, DtoInputPeerType.Channel);
    }

    [Fact]
    public async Task PictureOf_KeepsTheBytesWithThePhotos_AndTheNextCircuitDoesNotAsk()
    {
        // Arrange
        await Previews().PictureOf(InPrivateChat);

        // Act
        var again = await Previews().PictureOf(InPrivateChat);

        // Assert
        again.Should().StartWith("data:image/jpeg;base64,");
        _provider.MediaPreviewCalls.Should().ContainSingle();
        var saved = _cache.SavedEntries.Should().ContainSingle().Subject;
        saved.Id.Should().Be($"{ConversationKind.Private}:{SharedId}:55");
        saved.Store.Should().Be(CacheConstants.MediaPreviewsStoreName);
        saved.Entry.Should().BeEquivalentTo(Jpeg);
    }

    [Fact]
    public async Task PictureOf_WherePhotosAreNotCached_KeepsNothingOnDisk()
    {
        // Act
        var picture = await Previews(UserSettings.CacheEverything & ~UserSettings.CachePhotos).PictureOf(InPrivateChat);

        // Assert
        picture.Should().NotBeNull();
        _cache.SavedEntries.Should().BeEmpty();
        _cache.TryGetCalls.Should().Be(0);
    }

    [Fact]
    public async Task AProviderThatDrawsNoMedia_IsNotAsked()
    {
        // Arrange
        _provider.Capabilities = ProviderSets.AllCapabilities & ~ProviderCapabilities.MediaPictures;
        var previews = Previews();

        // Act
        var picture = await previews.PictureOf(InPrivateChat);

        // Assert
        previews.IsOffered.Should().BeFalse();
        picture.Should().BeNull();
        _provider.MediaPreviewCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task PictureOf_AMessageWithoutAPicture_IsNull_AndKeepsNothing()
    {
        // Arrange
        _provider.MediaPreviewHandler = (_, _) => [];

        // Act
        var picture = await Previews().PictureOf(InPrivateChat);

        // Assert
        picture.Should().BeNull();
        _cache.SavedEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task PictureOf_AFailedCall_IsNull_AndIsNotAskedAgain()
    {
        // Arrange
        _provider.MediaPreviewHandler = (_, _) => throw new InvalidOperationException("gone");
        var previews = Previews();

        // Act
        var first = await previews.PictureOf(InPrivateChat);
        var second = await previews.PictureOf(InPrivateChat);

        // Assert
        first.Should().BeNull();
        second.Should().BeNull();
        _provider.MediaPreviewCalls.Should().ContainSingle();
    }

    [Fact]
    public async Task PictureOf_AConversationTheSessionDoesNotList_IsNull()
    {
        // Act
        var picture = await Previews().PictureOf(InPrivateChat with { ConversationId = "404" });

        // Assert
        picture.Should().BeNull();
        _provider.MediaPreviewCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task PictureOf_AskedBeforeTheListHeldItsConversation_IsAskedAgainOnceItDoes()
    {
        // Arrange
        var appState = AppState();
        var listed = appState.Dialogs;
        appState.Dialogs = [];
        var previews = new MediaPreviews(appState);

        // Act
        var before = await previews.PictureOf(InPrivateChat);
        appState.Dialogs = listed;
        var after = await previews.PictureOf(InPrivateChat);

        // Assert
        before.Should().BeNull();
        after.Should().StartWith("data:image/jpeg;base64,");
    }
}
