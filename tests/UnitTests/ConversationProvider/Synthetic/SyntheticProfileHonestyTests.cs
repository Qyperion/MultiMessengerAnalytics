using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Synthetic;
using MultiMessengerAnalytics.TestData.Generation;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Synthetic;

public class SyntheticProfileHonestyTests
{
    [Fact]
    public void TheProfile_ListsEveryCapabilityEveryKindOfDataEveryAttachmentAndEveryKindOfConversation()
    {
        // Act
        var profile = SyntheticDataProvider.SyntheticProfile;

        // Assert
        Enum.GetValues<ProviderCapabilities>().Should().OnlyContain(capability => profile.Capabilities.HasFlag(capability));
        Enum.GetValues<ProviderData>().Should().OnlyContain(kind => profile.Data.HasFlag(kind));
        profile.MediaTypes.Should().BeEquivalentTo(ProviderMediaTypes.Attachments);
        profile.ConversationKinds.Should().Be(ConversationKinds.Private | ConversationKinds.Bots | ConversationKinds.Groups | ConversationKinds.Channels);
        profile.MessengerName.Should().Be(SyntheticConversationProviderInfo.MessengerDisplayName);
        profile.OwnChatName.Should().NotBe(ProviderProfile.DefaultOwnChatName);
        profile.CustomReactionEmoji.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task TheMessagesOfAnAccount_CarryEveryKindItsProviderLists()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);
        List<DtoMessage> messages = [];

        // Act
        foreach (var conversation in await SyntheticSessions.ConversationsAsync(provider))
            messages.AddRange(await SyntheticSessions.HistoryAsync(provider, conversation.InputPeer));

        // Assert
        ProviderDataEvidence.ShouldMatch(provider.Profile, messages);
        ProviderDataEvidence.ShouldListTheMediaOf(provider.Profile, messages);
    }

    [Fact]
    public async Task TheMemberListOfAGroup_HasRanksJoinDatesAndInviters_AsItsProviderSays()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);
        var group = (await provider.GetUserConversations(TestContext.Current.CancellationToken)).Chats.First(chat => chat.Title == WorldGenerator.MiddleGroupName);

        // Act
        var roster = await provider.GetChatRoster(group.Id, TestContext.Current.CancellationToken);

        // Assert
        roster.Users.Should().HaveCount(roster.Participants.Count);
        ProviderDataEvidence.InRoster(roster.Participants).Should().BeTrue();
        ProviderDataEvidence.InRosterJoins(roster.Participants).Should().BeTrue();
    }

    [Fact]
    public async Task TheChatsOfAnAccount_GiveThePeoplesContacts_AsItsProviderSays()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);
        var owner = await provider.GetUserInfo(TestContext.Current.CancellationToken);

        // Act
        var dialogs = (await provider.GetUserConversations(TestContext.Current.CancellationToken)).Dialogs;

        // Assert
        ProviderDataEvidence.InContacts(dialogs, owner.Id.Id).Should().BeTrue();
    }

    [Fact]
    public async Task TheListOfAnAccount_HoldsEveryKindOfConversation_TheChatWithOneselfAndTheServiceChat()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);
        var owner = await provider.GetUserInfo(TestContext.Current.CancellationToken);

        // Act
        var list = await provider.GetUserConversations(TestContext.Current.CancellationToken);

        // Assert
        list.Dialogs.Should().Contain(dialog => dialog.Recipient!.IsBot, "the world has a bot");
        list.Dialogs.Should().Contain(dialog => dialog.Id.Id == owner.Id.Id, "the chat with oneself goes by the owner's id");
        list.Dialogs.Should().ContainSingle(dialog => provider.Profile.ServiceAccountIds.Contains(dialog.Id.Id))
            .Which.Recipient!.FullName.Should().Be(SyntheticConversationProviderInfo.MessengerDisplayName);
        list.Chats.Select(chat => chat.Title).Should().Contain([WorldGenerator.SmallGroupName, WorldGenerator.MiddleGroupName, WorldGenerator.LargeGroupName]);
        list.Channels.Select(channel => channel.Title).Should().Contain([WorldGenerator.SignedChannelName, WorldGenerator.UnsignedChannelName]);
    }

    [Fact]
    public async Task APostOfAChannel_HasNoAuthorOfItsOwn_AndASignedOneNamesItsWriter()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);
        var channels = (await SyntheticSessions.ConversationsAsync(provider)).Where(conversation => conversation.Kind == ConversationKind.Channel).ToList();

        // Act
        var signed = await SyntheticSessions.HistoryAsync(provider, channels.Single(channel => channel.Title == WorldGenerator.SignedChannelName).InputPeer);
        var unsigned = await SyntheticSessions.HistoryAsync(provider, channels.Single(channel => channel.Title == WorldGenerator.UnsignedChannelName).InputPeer);

        // Assert
        signed.Concat(unsigned).Should().OnlyContain(post => post.IsPost && post.FromId.Length == 0);
        signed.Should().OnlyContain(post => !string.IsNullOrEmpty(post.PostAuthor));
        unsigned.Should().OnlyContain(post => string.IsNullOrEmpty(post.PostAuthor));
    }

    [Fact]
    public async Task AGroupNamesWhoReactedOnlyWhenAsked_AndAChatWithOnePersonNamesThemAtOnce()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);
        var conversations = await SyntheticSessions.ConversationsAsync(provider);
        var group = conversations.Single(conversation => conversation.Title == WorldGenerator.SmallGroupName);
        var partner = conversations.Single(conversation => conversation.Title == WorldGenerator.DailyPartner.FullName);
        var reacted = (await SyntheticSessions.HistoryAsync(provider, group.InputPeer)).First(message => message.Reactions is { Count: > 0 });

        // Act
        var reactors = await provider.GetMessageReactors(group.InputPeer, reacted.MessageId, TestContext.Current.CancellationToken);
        var partnerReactions = (await SyntheticSessions.HistoryAsync(provider, partner.InputPeer)).Where(message => message.Reactions is { Count: > 0 }).ToList();

        // Assert
        reacted.ReactorsFetched.Should().BeFalse();
        reacted.Reactions!.Should().OnlyContain(reaction => reaction.ReactorUserIds!.Count == 0);
        reactors.Should().HaveCount(reacted.Reactions!.Sum(reaction => reaction.Count));
        partnerReactions.Should().NotBeEmpty().And.OnlyContain(message => message.ReactorsFetched);
    }

    [Fact]
    public async Task ThePictures_ThePostCountersTheStickerPackAndTheAuthorsOutsideTheMemberList_AreThereToAskFor()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);
        var conversations = await SyntheticSessions.ConversationsAsync(provider);
        var list = await provider.GetUserConversations(TestContext.Current.CancellationToken);
        var media = conversations.Single(conversation => conversation.Title == WorldGenerator.DailyPartner.FullName);
        var mediaHistory = await SyntheticSessions.HistoryAsync(provider, media.InputPeer);
        var sticker = mediaHistory.First(message => message.Media.Type == DtoMediaType.Sticker);
        var photo = mediaHistory.First(message => message.Media.Type == DtoMediaType.Photo);
        var channel = conversations.Single(conversation => conversation.Title == WorldGenerator.UnsignedChannelName);
        var post = (await SyntheticSessions.HistoryAsync(provider, channel.InputPeer))[0];
        var hikers = conversations.Single(conversation => conversation.Title == WorldGenerator.LargeGroupName);
        var roster = await provider.GetChatRoster(hikers.Id, TestContext.Current.CancellationToken);
        var onRoster = roster.Users.Select(user => user.Id.Id).ToHashSet(StringComparer.Ordinal);
        var outsider = (await SyntheticSessions.HistoryAsync(provider, hikers.InputPeer))
            .First(message => message.FromId.Length > 0 && !onRoster.Contains(message.FromId));

        // Act
        var photos = await Task.WhenAll(list.Dialogs.Select(dialog => provider.GetPhoto(dialog.Recipient!, TestContext.Current.CancellationToken)));
        var groupPhotos = await Task.WhenAll(list.Chats.Select(chat => provider.GetChatPhoto(chat, TestContext.Current.CancellationToken)));
        var channelPhotos = await Task.WhenAll(list.Channels.Select(channel => provider.GetChannelPhoto(channel, TestContext.Current.CancellationToken)));
        var stickerPicture = await provider.GetStickerPreview(media.InputPeer, sticker.MessageId, TestContext.Current.CancellationToken);
        var packTitle = await provider.GetStickerSetTitle(sticker.Media.StickerSetId ?? 0, sticker.Media.StickerSetAccessHash ?? 0, TestContext.Current.CancellationToken);
        var photoPreview = await provider.GetMediaPreview(media.InputPeer, photo.MessageId, TestContext.Current.CancellationToken);
        var counters = await provider.GetMessageCounters(channel.InputPeer, [post.MessageId], TestContext.Current.CancellationToken);
        var authors = await provider.GetMessageAuthors(hikers.InputPeer, [new DtoMessageAuthor(outsider.FromId, outsider.MessageId)], TestContext.Current.CancellationToken);

        // Assert
        photos.Should().Contain(bytes => bytes.ToImageDataUri() != null).And.Contain(bytes => bytes.Length == 0, "some people set no photo");
        groupPhotos.Should().Contain(bytes => bytes.ToImageDataUri() != null);
        channelPhotos.Should().Contain(bytes => bytes.ToImageDataUri() != null);
        stickerPicture.ToImageDataUri().Should().NotBeNull();
        photoPreview.ToImageDataUri().Should().NotBeNull();
        packTitle.Should().NotBeNullOrEmpty();
        counters.Should().ContainSingle().Which.Views.Should().Be(post.Views);
        authors.Should().ContainSingle().Which.Id.Id.Should().Be(outsider.FromId);
    }

    [Fact]
    public async Task AMessageWithoutAPictureOrASticker_HasNoPreview()
    {
        // Arrange
        var provider = await SyntheticSessions.SignedInAsync(SyntheticScenarios.Normal);
        var chat = (await SyntheticSessions.ConversationsAsync(provider)).Single(conversation => conversation.Title == WorldGenerator.DailyPartner.FullName);
        var text = (await SyntheticSessions.HistoryAsync(provider, chat.InputPeer)).First(message => message.Media.Type == DtoMediaType.None);

        // Act
        var sticker = await provider.GetStickerPreview(chat.InputPeer, text.MessageId, TestContext.Current.CancellationToken);
        var preview = await provider.GetMediaPreview(chat.InputPeer, text.MessageId, TestContext.Current.CancellationToken);

        // Assert
        sticker.Should().BeEmpty();
        preview.Should().BeEmpty();
    }
}
