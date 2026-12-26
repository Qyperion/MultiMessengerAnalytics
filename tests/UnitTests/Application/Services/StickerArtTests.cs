using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class StickerArtTests
{
    private const string SharedId = "10";

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static readonly string PngUri = $"data:image/png;base64,{Convert.ToBase64String(Png)}";
    private static readonly MessagePlace InPrivateChat = new(ConversationKind.Private, SharedId, "55");

    private readonly FakeDataProvider _provider = new() { StickerPreviewHandler = (_, _) => Png, StickerSetTitleHandler = _ => "Lazy Panda" };
    private readonly FakeCacheService _cache = new();

    private StickerArt Art(UserSettings settings = UserSettings.CacheEverything)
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
        return new StickerArt(appState);
    }

    [Fact]
    public async Task PictureOf_AsksTheProviderOnce_HoweverOftenItIsWanted()
    {
        // Arrange
        var art = Art();

        // Act
        var first = await art.PictureOf(1, InPrivateChat);
        var second = await art.PictureOf(1, InPrivateChat with { MessageId = "56" });

        // Assert
        first.Should().Be(PngUri);
        second.Should().Be(PngUri);
        _provider.StickerPreviewCalls.Should().ContainSingle().Which.MessageId.Should().Be("55");
    }

    [Fact]
    public async Task PictureOf_ReadsTheStickerFromTheConversationOfItsKind()
    {
        // Arrange — a private chat, a group and a channel share the raw id.
        var art = Art();

        // Act
        await art.PictureOf(1, InPrivateChat);
        await art.PictureOf(2, InPrivateChat with { Kind = ConversationKind.Group });
        await art.PictureOf(3, InPrivateChat with { Kind = ConversationKind.Channel });

        // Assert
        _provider.StickerPreviewCalls.Select(call => call.Peer.PeerType)
            .Should().Equal(DtoInputPeerType.User, DtoInputPeerType.Chat, DtoInputPeerType.Channel);
    }

    [Fact]
    public async Task PictureOf_KeepsTheBytesWithThePhotos_AndTheNextCircuitDoesNotAsk()
    {
        // Arrange
        await Art().PictureOf(1, InPrivateChat);

        // Act
        var again = await Art().PictureOf(1, InPrivateChat);

        // Assert
        again.Should().Be(PngUri);
        _provider.StickerPreviewCalls.Should().ContainSingle();
        var saved = _cache.SavedEntries.Should().ContainSingle().Subject;
        saved.Id.Should().Be("picture:1");
        saved.Store.Should().Be(CacheConstants.StickersStoreName);
        saved.Entry.Should().BeEquivalentTo(Png);
    }

    [Fact]
    public async Task PictureOf_WherePhotosAreNotCached_KeepsNothingOnDisk()
    {
        // Arrange
        var art = Art(UserSettings.CacheEverything & ~UserSettings.CachePhotos);

        // Act
        var picture = await art.PictureOf(1, InPrivateChat);

        // Assert
        picture.Should().Be(PngUri);
        _cache.SavedEntries.Should().BeEmpty();
        _cache.TryGetCalls.Should().Be(0);
    }

    [Fact]
    public async Task AProviderThatDrawsNoStickers_IsNotAsked()
    {
        // Arrange
        _provider.Capabilities = ProviderSets.AllCapabilities & ~ProviderCapabilities.StickerPictures;
        var art = Art();

        // Act
        var picture = await art.PictureOf(1, InPrivateChat);
        var title = await art.PackTitleOf(100, 7);

        // Assert
        art.IsOffered.Should().BeFalse();
        picture.Should().BeNull();
        title.Should().BeNull();
        _provider.StickerPreviewCalls.Should().BeEmpty();
        _provider.StickerSetTitleCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task PictureOf_AStickerTheProviderCannotDraw_IsNull_AndIsNotAskedAgain()
    {
        // Arrange
        _provider.StickerPreviewHandler = (_, _) => throw new InvalidOperationException("gone");
        var art = Art();

        // Act
        var first = await art.PictureOf(1, InPrivateChat);
        var second = await art.PictureOf(1, InPrivateChat);

        // Assert
        first.Should().BeNull();
        second.Should().BeNull();
        _provider.StickerPreviewCalls.Should().ContainSingle();
        _cache.SavedEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task PictureOf_AConversationTheSessionDoesNotList_IsNull()
    {
        // Act
        var picture = await Art().PictureOf(1, InPrivateChat with { ConversationId = "404" });

        // Assert
        picture.Should().BeNull();
        _provider.StickerPreviewCalls.Should().BeEmpty();
    }

    [Fact]
    public async Task PictureOf_AConversationTheSessionDoesNotList_SaysNothingOfTheSticker_WhichAnotherChatStillDraws()
    {
        // Arrange
        var art = Art();

        // Act
        var fromAnUnlistedChat = await art.PictureOf(1, InPrivateChat with { ConversationId = "404" });
        var fromAListedOne = await art.PictureOf(1, InPrivateChat);

        // Assert
        fromAnUnlistedChat.Should().BeNull();
        fromAListedOne.Should().Be(PngUri);
    }

    [Fact]
    public async Task PackTitleOf_AsksOnce_AndKeepsTheTitle()
    {
        // Arrange
        var art = Art();

        // Act
        var first = await art.PackTitleOf(100, 7);
        var second = await art.PackTitleOf(100, 7);
        var inTheNextCircuit = await Art().PackTitleOf(100, 7);

        // Assert
        first.Should().Be("Lazy Panda");
        second.Should().Be("Lazy Panda");
        inTheNextCircuit.Should().Be("Lazy Panda");
        _provider.StickerSetTitleCalls.Should().Equal(100);
        _cache.SavedEntries.Should().ContainSingle().Which.Id.Should().Be("pack:100");
        Encoding.UTF8.GetString((byte[])_cache.SavedEntries[0].Entry).Should().Be("Lazy Panda");
    }
}
