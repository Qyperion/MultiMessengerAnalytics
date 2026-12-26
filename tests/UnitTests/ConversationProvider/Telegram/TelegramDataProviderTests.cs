using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Telegram;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Exceptions;

using TL;

using WTelegram;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram;

public class TelegramDataProviderTests
{
    private const string FakePhoneNumber = "+15550100000";

    [Fact]
    public void Profile_ALiveAccountCanBeAskedForEverythingAndTellsEverything()
    {
        // Arrange
        using var provider = new TelegramDataProvider(new FakeTelegramApiClient());

        // Act
        var profile = provider.Profile;

        // Assert
        profile.Capabilities.Should().Be(
            ProviderCapabilities.RemoteHistory | ProviderCapabilities.LiveUpdates | ProviderCapabilities.Photos
            | ProviderCapabilities.ReactorLookup | ProviderCapabilities.StickerPictures | ProviderCapabilities.MediaPictures
            | ProviderCapabilities.AuthorLookup);
        profile.Data.Should().Be(
            ProviderData.PostCounters | ProviderData.Roster | ProviderData.CallKinds | ProviderData.Edits | ProviderData.EditDates
            | ProviderData.ExactEdits | ProviderData.Albums | ProviderData.Forwards | ProviderData.ForwardDates | ProviderData.ForwardSources
            | ProviderData.ReplyLinks | ProviderData.TextEntities | ProviderData.MemberEvents | ProviderData.MediaDetails
            | ProviderData.PeopleContacts | ProviderData.DeclinedCalls | ProviderData.CallDurations
            | ProviderData.RosterJoins | ProviderData.Reactions | ProviderData.Seconds
            | ProviderData.Calls | ProviderData.StickerPacks | ProviderData.InlineBots | ProviderData.Polls | ProviderData.Formatting);
        profile.Capabilities.Should().Be(Enum.GetValues<ProviderCapabilities>().Aggregate((all, one) => all | one));
        profile.Data.Should().Be(Enum.GetValues<ProviderData>().Aggregate((all, one) => all | one));
    }

    [Fact]
    public void Profile_ListsTheServiceNotificationsAccount()
    {
        // Arrange
        using var provider = new TelegramDataProvider(new FakeTelegramApiClient());

        // Act & Assert
        provider.Profile.ServiceAccountIds.Should().Equal("777000");
    }

    [Fact]
    public async Task GetNextAuthProvider_NullCurrentProvider_ReturnsPhoneProvider()
    {
        // Arrange
        var apiClient = new FakeTelegramApiClient();
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var next = await provider.GetNextAuthProvider(null, TestContext.Current.CancellationToken);

        // Assert
        next.Should().BeOfType<PhoneAuthProvider>()
            .Which.Phone.Should().BeNull();
        apiClient.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task GetNextAuthProvider_PhoneProvider_SendsCodeAndReturnsCodeProvider()
    {
        // Arrange
        var apiClient = new FakeTelegramApiClient();
        using var provider = new TelegramDataProvider(apiClient);
        var phoneProvider = new PhoneAuthProvider(FakePhoneNumber);

        // Act
        var next = await provider.GetNextAuthProvider(phoneProvider, TestContext.Current.CancellationToken);

        // Assert
        next.Should().BeOfType<PhoneCodeAuthProvider>()
            .Which.Phone.Should().Be(phoneProvider.Phone);
        apiClient.SendCodePhone.Should().Be(phoneProvider.Phone);
    }

    [Fact]
    public async Task GetNextAuthProvider_PhoneProvider_CarriesWhereTheCodeWent()
    {
        // Arrange
        var delivery = new CodeDelivery(CodeChannel.App, CodeLength: 5);
        var apiClient = new FakeTelegramApiClient { SentDelivery = delivery };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var next = await provider.GetNextAuthProvider(new PhoneAuthProvider(FakePhoneNumber), TestContext.Current.CancellationToken);

        // Assert
        next.Should().BeOfType<PhoneCodeAuthProvider>()
            .Which.Delivery.Should().Be(delivery);
    }

    [Fact]
    public async Task GetNextAuthProvider_ResendCodeProvider_ResendsAndReturnsTheNewDelivery()
    {
        // Arrange
        var resent = new CodeDelivery(CodeChannel.Sms, CodeLength: 5);
        var apiClient = new FakeTelegramApiClient { ResentDelivery = resent };
        using var provider = new TelegramDataProvider(apiClient);
        await provider.GetNextAuthProvider(new PhoneAuthProvider(FakePhoneNumber), TestContext.Current.CancellationToken);

        // Act
        var next = await provider.GetNextAuthProvider(new ResendCodeAuthProvider(FakePhoneNumber), TestContext.Current.CancellationToken);

        // Assert
        next.Should().BeOfType<PhoneCodeAuthProvider>()
            .Which.Should().Match<PhoneCodeAuthProvider>(step => step.Phone == FakePhoneNumber && step.Delivery == resent);
        apiClient.ResendCodePhone.Should().Be(FakePhoneNumber);
    }

    [Fact]
    public async Task GetNextAuthProvider_PhoneProvider_ForwardsCancellationTokenToSendCode()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var apiClient = new FakeTelegramApiClient();
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        await provider.GetNextAuthProvider(new PhoneAuthProvider(FakePhoneNumber), cts.Token);

        // Assert
        apiClient.SendCodeToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetNextAuthProvider_PhoneCodeProvider_AcceptsThePhoneAndCode()
    {
        // Arrange
        var apiClient = new FakeTelegramApiClient();
        using var provider = new TelegramDataProvider(apiClient);
        var phoneProvider = new PhoneAuthProvider(FakePhoneNumber);
        await provider.GetNextAuthProvider(phoneProvider, TestContext.Current.CancellationToken);

        // Act
        var next = await provider.GetNextAuthProvider(
            new PhoneCodeAuthProvider(phoneProvider.Phone!) { Code = "12345" },
            TestContext.Current.CancellationToken);

        // Assert
        next.Should().BeNull();
        apiClient.AcceptedPhone.Should().Be(phoneProvider.Phone);
        apiClient.AcceptedCode.Should().Be("12345");
    }

    [Fact]
    public async Task GetNextAuthProvider_PhoneCodeProvider_WhenPasswordRequired_ReturnsPasswordProvider()
    {
        // Arrange
        var apiClient = new FakeTelegramApiClient
        {
            AcceptCodeException = new PasswordRequiredException()
        };
        using var provider = new TelegramDataProvider(apiClient);
        await provider.GetNextAuthProvider(new PhoneAuthProvider(FakePhoneNumber), TestContext.Current.CancellationToken);

        // Act
        var next = await provider.GetNextAuthProvider(
            new PhoneCodeAuthProvider(FakePhoneNumber) { Code = "12345" },
            TestContext.Current.CancellationToken);

        // Assert
        next.Should().BeOfType<PasswordAuthProvider>()
            .Which.Phone.Should().Be(FakePhoneNumber);
    }

    [Fact]
    public async Task GetNextAuthProvider_PhoneCodeProvider_WhenPasswordRequired_CarriesTheHint()
    {
        // Arrange
        var apiClient = new FakeTelegramApiClient
        {
            AcceptCodeException = new PasswordRequiredException { Hint = "first car" }
        };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var next = await provider.GetNextAuthProvider(
            new PhoneCodeAuthProvider(FakePhoneNumber) { Code = "12345" },
            TestContext.Current.CancellationToken);

        // Assert
        next.Should().BeOfType<PasswordAuthProvider>()
            .Which.Hint.Should().Be("first car");
    }

    [Fact]
    public async Task GetNextAuthProvider_PhoneCodeProvider_WhenAcceptCodeFails_PropagatesTheFailure()
    {
        // Arrange
        var failure = new InvalidOperationException("connection lost");
        var apiClient = new FakeTelegramApiClient { AcceptCodeException = failure };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var act = async () => await provider.GetNextAuthProvider(
            new PhoneCodeAuthProvider(FakePhoneNumber) { Code = "12345" },
            TestContext.Current.CancellationToken);

        // Assert
        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
    }

    [Fact]
    public async Task GetNextAuthProvider_PhoneCodeProvider_WhenCodeInvalid_PropagatesInvalidVerificationCodeException()
    {
        // Arrange
        var apiClient = new FakeTelegramApiClient
        {
            AcceptCodeException = new InvalidVerificationCodeException()
        };
        using var provider = new TelegramDataProvider(apiClient);
        await provider.GetNextAuthProvider(new PhoneAuthProvider(FakePhoneNumber), TestContext.Current.CancellationToken);

        // Act
        var act = async () => await provider.GetNextAuthProvider(
            new PhoneCodeAuthProvider(FakePhoneNumber) { Code = "00000" },
            TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<InvalidVerificationCodeException>();
    }

    [Fact]
    public async Task GetNextAuthProvider_PhoneCodeProvider_WhenCodeExpired_PropagatesTheRejection()
    {
        // Arrange
        var apiClient = new FakeTelegramApiClient
        {
            AcceptCodeException = new SignInRejectedException(SignInRejection.CodeExpired)
        };
        using var provider = new TelegramDataProvider(apiClient);
        await provider.GetNextAuthProvider(new PhoneAuthProvider(FakePhoneNumber), TestContext.Current.CancellationToken);

        // Act
        var act = async () => await provider.GetNextAuthProvider(
            new PhoneCodeAuthProvider(FakePhoneNumber) { Code = "00000" },
            TestContext.Current.CancellationToken);

        // Assert
        (await act.Should().ThrowAsync<SignInRejectedException>()).Which.Reason.Should().Be(SignInRejection.CodeExpired);
    }

    [Fact]
    public async Task GetNextAuthProvider_PhoneCodeProvider_ForwardsCancellationTokenToAcceptCode()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var apiClient = new FakeTelegramApiClient();
        using var provider = new TelegramDataProvider(apiClient);
        await provider.GetNextAuthProvider(new PhoneAuthProvider(FakePhoneNumber), TestContext.Current.CancellationToken);

        // Act
        await provider.GetNextAuthProvider(new PhoneCodeAuthProvider(FakePhoneNumber) { Code = "1" }, cts.Token);

        // Assert
        apiClient.AcceptCodeToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetNextAuthProvider_PasswordProvider_CallsAcceptPasswordAndReturnsNull()
    {
        // Arrange
        var apiClient = new FakeTelegramApiClient();
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var next = await provider.GetNextAuthProvider(
            new PasswordAuthProvider(FakePhoneNumber) { Password = "fake-password" },
            TestContext.Current.CancellationToken);

        // Assert
        next.Should().BeNull();
        apiClient.AcceptedPassword.Should().Be("fake-password");
    }

    [Fact]
    public async Task GetNextAuthProvider_PasswordProvider_ForwardsCancellationTokenToAcceptPassword()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var apiClient = new FakeTelegramApiClient();
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        await provider.GetNextAuthProvider(new PasswordAuthProvider(FakePhoneNumber) { Password = "fake-password" }, cts.Token);

        // Assert
        apiClient.AcceptPasswordToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetNextAuthProvider_PasswordProvider_WhenPasswordInvalid_PropagatesInvalidPasswordException()
    {
        // Arrange
        var apiClient = new FakeTelegramApiClient
        {
            AcceptPasswordException = new InvalidPasswordException()
        };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var act = async () => await provider.GetNextAuthProvider(
            new PasswordAuthProvider(FakePhoneNumber) { Password = "wrong-password" },
            TestContext.Current.CancellationToken);

        // Assert
        await act.Should().ThrowAsync<InvalidPasswordException>();
    }

    [Fact]
    public void IsAuthorized_ReturnsInnerClientValue()
    {
        // Arrange
        var apiClient = new FakeTelegramApiClient { IsAuthorized = true };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var isAuthorized = provider.IsAuthorized;

        // Assert
        isAuthorized.Should().BeTrue();
    }

    [Fact]
    public async Task GetUserInfo_ForwardsCallAndReturnsResult()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var expected = new DtoUser { Id = "7" };
        var apiClient = new FakeTelegramApiClient { UserInfo = expected };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var actual = await provider.GetUserInfo(cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        apiClient.GetUserInfoToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetUserConversations_ForwardsCallAndReturnsResult()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var expected = new DtoUserConversations();
        var apiClient = new FakeTelegramApiClient { Conversations = expected };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var actual = await provider.GetUserConversations(cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        apiClient.GetUserConversationsToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetUserConversations_WithoutToken_ForwardsDefaultToken()
    {
        var expected = new DtoUserConversations();
        var apiClient = new FakeTelegramApiClient { Conversations = expected };
        using var provider = new TelegramDataProvider(apiClient);

#pragma warning disable MA0040 // Omitting the argument exercises the provider's default token.
        var actual = await provider.GetUserConversations();
#pragma warning restore MA0040

        actual.Should().BeSameAs(expected);
        apiClient.GetUserConversationsToken.Should().Be(CancellationToken.None);
    }

    [Fact]
    public async Task GetPhoto_UserWithoutAccessHash_ForwardsSameUserAndReturnsBytes()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var user = new DtoUser { Id = "5" };
        var expected = new byte[] { 1, 2, 3 };
        var apiClient = new FakeTelegramApiClient { PhotoBytes = expected };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var actual = await provider.GetPhoto(user, cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        apiClient.GetPhotoUser.Should().BeSameAs(user);
        apiClient.GetPhotoToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetPhoto_UserWithAccessHashAndMissingPhotoLocation_LoadsEffectiveUserBeforeRequestingPhoto()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var requestedUser = new DtoUser { Id = "5", AccessHash = "6" };
        var loadedUser = new DtoUser { Id = "5", AccessHash = "6" };
        var expected = new byte[] { 4, 5, 6 };
        var apiClient = new FakeTelegramApiClient { UserInfoById = loadedUser, PhotoBytes = expected };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var actual = await provider.GetPhoto(requestedUser, cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        apiClient.GetUserInfoByIdUserId.Should().Be(5);
        apiClient.GetUserInfoByIdAccessHash.Should().Be(6);
        apiClient.GetUserInfoByIdToken.Should().Be(cts.Token);
        apiClient.GetPhotoUser.Should().BeSameAs(loadedUser);
        apiClient.GetPhotoToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetPhoto_WhenInnerReturnsNull_ReturnsEmptyBytes()
    {
        // Arrange
        var apiClient = new FakeTelegramApiClient { PhotoBytes = null! };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var actual = await provider.GetPhoto(new DtoUser { Id = "5" }, TestContext.Current.CancellationToken);

        // Assert
        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetChatRoster_ForwardsTheGroupAndReturnsResult()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var expected = new DtoChatRoster
        {
            Users = [new DtoUser { Id = "1" }],
            Participants = [new DtoChatParticipant { UserId = "1", Rank = DtoChatParticipantRank.Creator }],
        };
        var apiClient = new FakeTelegramApiClient { ChatRoster = expected };
        using var provider = new TelegramDataProvider(apiClient);

        var group = new DtoInputPeer { Id = "42", PeerType = DtoInputPeerType.Supergroup, AccessHash = "7" };

        // Act
        var actual = await provider.GetChatRoster(group, cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        apiClient.GetChatRosterGroup.Should().BeSameAs(group);
        apiClient.GetChatRosterToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetMessagesCount_ForwardsInputPeerAndReturnsContainerCount()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var inputPeer = new DtoInputPeer { Id = "42" };
        var apiClient = new FakeTelegramApiClient { LastMessageContainer = new DtoMessagesContainer { Count = 17 } };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var count = await provider.GetMessagesCount(inputPeer, cts.Token);

        // Assert
        count.Should().Be(17);
        apiClient.LastMessageInputPeer.Should().BeSameAs(inputPeer);
        apiClient.LastMessageToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetRequestedMessages_ForwardsDownloadParametersAndReturnsResult()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var inputPeer = new DtoInputPeer { Id = "42" };
        var expected = new[] { new DtoMessage { MessageId = "100" } };
        var apiClient = new FakeTelegramApiClient { NewMessages = expected };
        using var provider = new TelegramDataProvider(apiClient);
        var parameters = new MessageDownloadParameters
        {
            InputPeer = inputPeer,
            LastMessageId = "88",
            Offset = 3,
            MinMessageId = "55",
        };

        // Act
        var actual = await provider.GetRequestedMessages(parameters, cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        apiClient.NewMessagesInputPeer.Should().BeSameAs(inputPeer);
        apiClient.NewMessagesLastMessageId.Should().Be("88");
        apiClient.NewMessagesOffset.Should().Be(3);
        apiClient.NewMessagesMinId.Should().Be(55);
        apiClient.NewMessagesToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetChatPhoto_ForwardsChatAndReturnsBytes()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var chat = new DtoChat { Id = "42" };
        var expected = new byte[] { 7, 8, 9 };
        var apiClient = new FakeTelegramApiClient { ChatPhotoBytes = expected };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var actual = await provider.GetChatPhoto(chat, cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        apiClient.GetChatPhotoChat.Should().BeSameAs(chat);
        apiClient.GetChatPhotoToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetChannelPhoto_WhenInnerReturnsNull_ForwardsChannelAndReturnsEmptyBytes()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var channel = new DtoChannel { Id = "42" };
        var apiClient = new FakeTelegramApiClient { ChannelPhotoBytes = null! };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var actual = await provider.GetChannelPhoto(channel, cts.Token);

        // Assert
        actual.Should().BeEmpty();
        apiClient.GetChannelPhotoChannel.Should().BeSameAs(channel);
        apiClient.GetChannelPhotoToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetMessageReactors_ForwardsPeerAndMessageIdAndReturnsResult()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var inputPeer = new DtoInputPeer { Id = "42" };
        IReadOnlyList<DtoMessageReactor> expected = [new DtoMessageReactor("👍", IsCustomEmoji: false, UserId: "7")];
        var apiClient = new FakeTelegramApiClient { MessageReactors = expected };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var actual = await provider.GetMessageReactors(inputPeer, "100", cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        apiClient.MessageReactorsInputPeer.Should().BeSameAs(inputPeer);
        apiClient.MessageReactorsMessageId.Should().Be("100");
        apiClient.MessageReactorsToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetMessageAuthors_ForwardsTheAuthorsAndReturnsWhomTelegramNamed()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        IReadOnlyList<DtoMessageAuthor> authors = [new DtoMessageAuthor("7", "100")];
        IReadOnlyList<DtoUser> expected = [new DtoUser { Id = "7", FirstName = "Ivan" }];
        var apiClient = new FakeTelegramApiClient { MessageAuthors = expected };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var actual = await provider.GetMessageAuthors(new DtoInputPeer { Id = "42" }, authors, cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        apiClient.MessageAuthorsAsked.Should().BeSameAs(authors);
        apiClient.MessageAuthorsToken.Should().Be(cts.Token);
    }

    [Fact]
    public async Task GetMessageCounters_ForwardsPeerAndMessageIdsAndReturnsResult()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        var inputPeer = new DtoInputPeer { Id = "42" };
        IReadOnlyList<string> messageIds = ["100", "101"];
        IReadOnlyList<DtoMessageCounters> expected = [new DtoMessageCounters("100", Views: 30, ForwardsCount: 2, CommentsCount: null)];
        var apiClient = new FakeTelegramApiClient { MessageCounters = expected };
        using var provider = new TelegramDataProvider(apiClient);

        // Act
        var actual = await provider.GetMessageCounters(inputPeer, messageIds, cts.Token);

        // Assert
        actual.Should().BeSameAs(expected);
        apiClient.MessageCountersInputPeer.Should().BeSameAs(inputPeer);
        apiClient.MessageCountersMessageIds.Should().BeSameAs(messageIds);
        apiClient.MessageCountersToken.Should().Be(cts.Token);
    }

    [Theory]
    [MemberData(nameof(DataCalls))]
    public async Task ADataCall_ThrottledByTelegram_SaysSoInTheWordsEveryProviderShares(string call, Func<TelegramDataProvider, Task> make)
    {
        // Arrange
        var answer = new RpcException(420, "FLOOD_WAIT_X", 42);
        using var provider = new TelegramDataProvider(new FakeTelegramApiClient { DataCallException = answer });

        // Act
        var act = () => make(provider);

        // Assert
        var throttled = (await act.Should().ThrowAsync<ProviderThrottledException>(call)).Which;
        throttled.RetryAfter.Should().Be(TimeSpan.FromSeconds(42));
        throttled.MessengerName.Should().Be(provider.Profile.MessengerName);
        throttled.InnerException.Should().BeSameAs(answer);
    }

    public static TheoryData<string, Func<TelegramDataProvider, Task>> DataCalls()
    {
        var peer = new DtoInputPeer { Id = "42" };
        var none = CancellationToken.None;
        return new TheoryData<string, Func<TelegramDataProvider, Task>>
        {
            { nameof(IDataProvider.GetUserConversations), provider => provider.GetUserConversations(none) },
            { nameof(IDataProvider.GetUserInfo), provider => provider.GetUserInfo(none) },
            { nameof(IDataProvider.GetPhoto), provider => provider.GetPhoto(new DtoUser { Id = "5", AccessHash = "6" }, none) },
            { nameof(IDataProvider.GetChatPhoto), provider => provider.GetChatPhoto(new DtoChat { Id = "42" }, none) },
            { nameof(IDataProvider.GetChannelPhoto), provider => provider.GetChannelPhoto(new DtoChannel { Id = "42" }, none) },
            { nameof(IDataProvider.GetChatRoster), provider => provider.GetChatRoster(peer, none) },
            { nameof(IDataProvider.GetMessagesCount), provider => provider.GetMessagesCount(peer, none) },
            { nameof(IDataProvider.GetLastMessageContainer), provider => provider.GetLastMessageContainer(peer, none) },
            {
                nameof(IDataProvider.GetRequestedMessages),
                provider => provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = peer }, none)
            },
            { nameof(IDataProvider.GetMessageReactors), provider => provider.GetMessageReactors(peer, "100", none) },
            { nameof(IDataProvider.GetMessageCounters), provider => provider.GetMessageCounters(peer, ["100"], none) },
            { nameof(IDataProvider.GetMessageAuthors), provider => provider.GetMessageAuthors(peer, [new DtoMessageAuthor("7", "100")], none) },
        };
    }

    [Fact]
    public async Task ADataCall_WhenTheConnectionBreaks_IsWorthAnotherTry()
    {
        // Arrange
        var fault = new WTException("Connection shut down");
        using var provider = new TelegramDataProvider(new FakeTelegramApiClient { DataCallException = fault });

        // Act
        var act = () => provider.GetUserConversations(TestContext.Current.CancellationToken);

        // Assert
        (await act.Should().ThrowAsync<TransientProviderException>()).Which.InnerException.Should().BeSameAs(fault);
    }

    [Fact]
    public async Task ADataCall_Canceled_IsWorthAnotherTryUnlessItsCallerCanceledIt()
    {
        // Arrange
        using var provider = new TelegramDataProvider(new FakeTelegramApiClient { DataCallException = new TaskCanceledException() });
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        // Act
        var act = () => provider.GetUserConversations(stop.Token);

        // Assert
        await act.Should().ThrowAsync<TransientProviderException>("the client cancels what it was sending over a lost connection");
        await stop.CancelAsync();
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task ADataCall_TurnedDownByTelegram_FailsWithTheAnswerAsGiven()
    {
        // Arrange
        var answer = new RpcException(400, "CHANNEL_PRIVATE");
        using var provider = new TelegramDataProvider(new FakeTelegramApiClient { DataCallException = answer });

        // Act
        var act = () => provider.GetUserConversations(TestContext.Current.CancellationToken);

        // Assert
        (await act.Should().ThrowAsync<RpcException>()).Which.Should().BeSameAs(answer);
    }

    [Fact]
    public async Task GetNextAuthProvider_ThrottledByTelegram_KeepsTheAnswerAsGivenForTheSignInStep()
    {
        // Arrange
        var answer = new RpcException(420, "FLOOD_WAIT_X", 42);
        using var provider = new TelegramDataProvider(new FakeTelegramApiClient { AcceptCodeException = answer });

        // Act
        var act = async () => await provider.GetNextAuthProvider(
            new PhoneCodeAuthProvider(FakePhoneNumber) { Code = "12345" },
            TestContext.Current.CancellationToken);

        // Assert
        (await act.Should().ThrowAsync<RpcException>()).Which.Should().BeSameAs(answer);
    }

    [Fact]
    public void Dispose_DisposableInnerClient_DisposesOnce()
    {
        // Arrange
        var apiClient = new FakeTelegramApiClient();
        var provider = new TelegramDataProvider(apiClient);

        // Act
        provider.Dispose();
        provider.Dispose();

        // Assert
        apiClient.DisposeCount.Should().Be(1);
    }
}
