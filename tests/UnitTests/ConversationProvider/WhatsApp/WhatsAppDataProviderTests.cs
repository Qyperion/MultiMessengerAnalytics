using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Corpus;
using MultiMessengerAnalytics.ConversationProvider.Models;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;
using System.IO.Compression;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.WhatsAppFiles;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp;

public class WhatsAppDataProviderTests
{
    private static readonly string AlexId = ExportIds.Of("Alex");
    private static readonly string OstapAccountId = WhatsAppAccount.IdOfProfile("Ostap");

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static byte[] AlexChat(params string[] lines) => Archive((AndroidTextName, Utf8(Lines(lines))));

    private static readonly byte[] PhoneChatWithAlex = AlexChat("19.11.26, 20:21 - Alex: hi", "19.11.26, 20:22 - Ostap: hello");

    private static readonly byte[] PhoneGroup = Archive(("WhatsApp Chat with Weekend hike.txt", Utf8(Lines(
        "19.11.26, 20:20 - Ostap created group \"Weekend hike\"",
        "19.11.26, 20:20 - Ostap added Alex",
        "19.11.26, 20:21 - Alex: hi",
        "19.11.26, 20:22 - Daria: hello"))));

    private static FileImportAuthProvider File(byte[] content, string name) =>
        new() { Content = ZipArchives.Upload(content), FileName = name, Length = content.Length, TimeZone = TestTimeZones.Kyiv };

    private static Task<WhatsAppDataProvider> OpenAsync(RecordingConversationProviderCache? cache = null) =>
        FileImports.OpenAsync(new WhatsAppDataProvider(cache ?? new RecordingConversationProviderCache()));

    private static async Task<WhatsAppDataProvider> ImportedAsync(byte[] content, string name) =>
        await FileImports.ImportedAsync(await OpenAsync(), File(content, name));

    private static async Task<FileImportRejectedException> RejectionAsync(byte[] content, string name = "Alex.zip") =>
        await FileImports.RejectionAsync(await OpenAsync(), File(content, name));

    [Fact]
    public void TheProvider_IsOfferedAsAFileToImport_NotAsAnAccountToSignInTo()
    {
        // Act
        var info = new WhatsAppConversationProvider().GetConversationProviderInfo();

        // Assert
        info.ProviderName.Should().Be("WhatsApp export");
        info.MessengerName.Should().Be("WhatsApp");
        info.ImageSrc.Should().StartWith("data:image/png;base64,", "the first screen of sign-in shows the messenger's logo");
        info.ImportsFile.Should().BeTrue();
        info.AcceptsOwnApiCredentials.Should().BeFalse();
        info.ImportGuide!.Extensions.Should().Equal(".zip", ".txt");
        info.ImportGuide.Ways.Should().BeEmpty("a file of any source is a chat of its own, never a part of an export");
        info.ImportGuide.Places.Select(place => place.Title).Should().Equal("Android", "iPhone", "WhatsApp Web");
        info.ImportGuide.Steps.Should().BeEmpty();
    }

    [Fact]
    public async Task Profile_TheFileCanBeAskedForNothingMore_TellsWhatSomeSourceDoes_AndNamesItsSource()
    {
        // Act
        var profile = (await OpenAsync()).Profile;

        // Assert
        profile.SourceName.Should().Be("A WhatsApp chat export");
        profile.Capabilities.Should().Be(ProviderCapabilities.None);
        profile.Data.Should().Be(
            ProviderData.Seconds | ProviderData.ReplyLinks | ProviderData.Albums | ProviderData.Edits | ProviderData.Forwards
            | ProviderData.Calls | ProviderData.CallKinds | ProviderData.CallDurations | ProviderData.MemberEvents
            | ProviderData.Formatting,
            "a chat tells the kinds its own source does: Web's and iPhone's times have seconds, Web's archive tells replies and marks forwards, a phone marks edits and leaves the marks of formatting, iPhone writes every call, a group who joined and left");
        profile.ConversationKinds.Should().Be(ConversationKinds.Private | ConversationKinds.Groups);
        profile.MessengerName.Should().Be("WhatsApp");
        profile.OwnChatName.Should().Be("Message yourself");
        profile.CustomReactionEmoji.Should().BeNull();
        profile.UnattributedReactions.Should().BeNull();
        profile.OwnNotes.Should().BeEmpty("what a file lacks is told in the one sentence every tab gives");
        profile.MediaTypes.Should().BeEquivalentTo(
            Enum.GetValues<WhatsAppMedia>().Where(media => media != WhatsAppMedia.None).Select(WhatsAppMessages.TypeOf).Distinct(),
            "the profile lists exactly the media types the reader writes");
    }

    [Fact]
    public async Task GetNextAuthProvider_APhonesChatWithOnePerson_IsImportedAtOnce_AsTheAccountItsProfileNames()
    {
        // Arrange
        var provider = await OpenAsync();

        // Act
        var imported = (await provider.GetNextAuthProvider(File(PhoneChatWithAlex, "Alex.zip"), Cancellation))
            .Should().BeOfType<FileImportedAuthProvider>().Subject;
        var owner = await provider.GetUserInfo(Cancellation);

        // Assert
        imported.Summary.Should().BeEquivalentTo(new { PrivateChats = 1, Groups = 0, Messages = 2L, IsSingleChat = true }, options => options.ExcludingMissingMembers());
        owner.Id.Id.Should().Be(OstapAccountId);
        owner.FullName.Should().Be("Ostap");
        (await provider.GetUserConversations(Cancellation)).Dialogs.Should().ContainSingle().Which.Recipient!.Id.Id.Should().Be(AlexId);
    }

    [Fact]
    public async Task GetNextAuthProvider_AWebChatFirst_IsTheAccountOfWebNamedYou()
    {
        // Act
        var provider = await ImportedAsync(WebArchive(Lines("[11/19/26, 8:21:47 PM] Alex: hi", "[11/19/26, 8:21:48 PM] You: hello")), "Alex.zip");
        var owner = await provider.GetUserInfo(Cancellation);

        // Assert
        owner.Id.Id.Should().Be(WhatsAppAccount.WebOwnerId);
        owner.FullName.Should().Be("You");
    }

    [Fact]
    public async Task GetNextAuthProvider_AGroupFirst_AsksWhichAuthorIsTheUser_AndTheirAuthorBecomesTheAccount()
    {
        // Arrange
        var provider = await OpenAsync();

        // Act
        var question = (await provider.GetNextAuthProvider(File(PhoneGroup, "Weekend hike.zip"), Cancellation))
            .Should().BeOfType<FileImportOwnerAuthProvider>().Subject;
        var daria = question.Authors.Single(author => author.Name == "Daria");
        await provider.GetNextAuthProvider(question with { OwnerUserId = daria.UserId }, Cancellation);
        var owner = await provider.GetUserInfo(Cancellation);

        // Assert
        question.Authors.Select(author => author.Name).Should().BeEquivalentTo("Alex", "Daria");
        owner.Id.Id.Should().Be(daria.UserId, "the chat's rows are written under the author's id before the user is asked");
        owner.FullName.Should().Be("Daria");
    }

    [Fact]
    public async Task GetNextAuthProvider_AGroupFirst_WhoseEventsNameMembersWhoNeverWrote_AsksOnlyAboutItsAuthors()
    {
        // Arrange
        var provider = await OpenAsync();
        var group = Archive(("WhatsApp Chat with Weekend hike.txt", Utf8(Lines(
            "19.11.26, 20:20 - Messages and calls are end-to-end encrypted. Tap to learn more.",
            "19.11.26, 20:20 - Ostap added Alex",
            "19.11.26, 20:21 - Alex: hi",
            "19.11.26, 20:22 - Daria: hello",
            "19.11.26, 20:23 - Ostap left"))));

        // Act
        var question = (await provider.GetNextAuthProvider(File(group, "Weekend hike.zip"), Cancellation))
            .Should().BeOfType<FileImportOwnerAuthProvider>().Subject;

        // Assert
        question.Authors.Select(author => author.Name).Should().BeEquivalentTo(["Alex", "Daria"], "Ostap, whom only the group's events name, wrote nothing");
    }

    // A phone writes what the owner did as "you": nothing here tells which author the owner is.
    private static readonly byte[] PhoneGroupWhereTheOwnerActs = Archive(("WhatsApp Chat with Weekend hike.txt", Utf8(Lines(
        "19.11.26, 20:20 - Messages and calls are end-to-end encrypted. Tap to learn more.",
        "19.11.26, 20:20 - Alex added you",
        "19.11.26, 20:21 - Alex: hi",
        "19.11.26, 20:22 - Ostap: hello",
        "19.11.26, 20:23 - Daria: hey",
        "19.11.26, 20:24 - You removed Daria",
        "19.11.26, 20:25 - You changed the subject from \"Walk\" to \"Hike\""))));

    [Fact]
    public async Task GetNextAuthProvider_AGroupFirst_WhereTheOwnerActs_GivesTheOwnersPartInItsEventsToTheAuthorPicked()
    {
        // Arrange
        var provider = await OpenAsync();
        var question = (await provider.GetNextAuthProvider(File(PhoneGroupWhereTheOwnerActs, "Weekend hike.zip"), Cancellation))
            .Should().BeOfType<FileImportOwnerAuthProvider>().Subject;
        var ostap = question.Authors.Single(author => author.Name == "Ostap");

        // Act
        await provider.GetNextAuthProvider(question with { OwnerUserId = ostap.UserId }, Cancellation);

        // Assert
        var group = (await provider.GetUserConversations(Cancellation)).Chats.Single();
        string alexId = AlexId, dariaId = ExportIds.Of("Daria");
        (await EventsOfAsync(provider, group.Id)).Should().Equal(
            (DtoMembershipEventType.Joined, ostap.UserId, alexId),
            (DtoMembershipEventType.Left, dariaId, ostap.UserId),
            (DtoMembershipEventType.TitleChanged, string.Empty, ostap.UserId));
        question.Authors.Select(author => author.Name).Should().BeEquivalentTo(["Alex", "Ostap", "Daria"], "the owner's part in the events is no author");
        (await provider.GetChatRoster(group.Id, Cancellation)).Users.Select(user => user.Id.Id).Should().Equal(alexId, ostap.UserId, dariaId);
        group.MembersCount.Should().Be(3);
    }

    [Fact]
    public async Task GetNextAuthProvider_AGroupFirst_WhereTheOwnerActs_WithNoAuthorTheUsers_LeavesTheOwnerOutOfItsEvents()
    {
        // Arrange
        var provider = await OpenAsync();
        var question = (FileImportOwnerAuthProvider)(await provider.GetNextAuthProvider(File(PhoneGroupWhereTheOwnerActs, "Weekend hike.zip"), Cancellation))!;

        // Act
        var imported = (await provider.GetNextAuthProvider(question with { OwnerUserId = null }, Cancellation))
            .Should().BeOfType<FileImportedAuthProvider>().Subject;

        // Assert
        var group = (await provider.GetUserConversations(Cancellation)).Chats.Single();
        (await EventsOfAsync(provider, group.Id)).Should().Equal(
            (DtoMembershipEventType.Left, ExportIds.Of("Daria"), string.Empty),
            (DtoMembershipEventType.TitleChanged, string.Empty, string.Empty));
        imported.Summary.Should().BeEquivalentTo(
            new { Messages = 3L, ServiceLines = 2 }, options => options.ExcludingMissingMembers(),
            "\"Alex added you\" names no one else, so it stays a line of WhatsApp's own, and the two events left are no one's messages");
        (await provider.GetChatRoster(group.Id, Cancellation)).Users.Should().HaveCount(3);
        group.Should().BeEquivalentTo(new { MessagesCount = 5, MembersCount = 3 }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task GetNextAuthProvider_AGroupTheOwnerWroteNothingIn_ChosenWithAChatThatTellsTheOwner_GivesTheOwnersPartInItsEventsToTheAccount()
    {
        // Arrange
        var provider = await OpenAsync();
        var group = Archive(("WhatsApp Chat with Weekend hike.txt", Utf8(Lines(
            "19.11.26, 20:20 - Messages and calls are end-to-end encrypted. Tap to learn more.",
            "19.11.26, 20:20 - Alex added you",
            "19.11.26, 20:21 - Alex: hi",
            "19.11.26, 20:22 - Daria: hey",
            "19.11.26, 20:24 - You removed Daria"))));
        var files = new InMemoryChosenFiles(("Weekend hike.zip", group), ("Alex.zip", PhoneChatWithAlex));

        // Act
        await provider.GetNextAuthProvider(new FileImportAuthProvider { Files = files, TimeZone = TestTimeZones.Kyiv }, Cancellation);

        // Assert
        var groupId = (await provider.GetUserConversations(Cancellation)).Chats.Single().Id;
        (await EventsOfAsync(provider, groupId)).Should().Equal(
            (DtoMembershipEventType.Joined, OstapAccountId, AlexId),
            (DtoMembershipEventType.Left, ExportIds.Of("Daria"), OstapAccountId));
        (await provider.GetChatRoster(groupId, Cancellation)).Users.Select(user => user.Id.Id).Should().Contain(OstapAccountId)
            .And.NotContain(ExportOwnerPlaceholder.UserId);
    }

    private static async Task<IEnumerable<(DtoMembershipEventType Type, string Affected, string Actor)>> EventsOfAsync(WhatsAppDataProvider provider, string groupId)
    {
        var messages = await provider.GetRequestedMessages(
            new MessageDownloadParameters { InputPeer = new DtoInputPeer { Id = groupId, PeerType = DtoInputPeerType.Chat } }, Cancellation);
        return messages
            .Reverse()
            .Where(message => message.ServiceAction is not null)
            .Select(message => (message.ServiceAction!.Type, string.Join(",", message.ServiceAction.AffectedUserIds ?? []), message.ServiceAction.ActorUserId))
            .ToList();
    }

    [Fact]
    public async Task GetNextAuthProvider_TheSameFileAgain_ChangesNothing()
    {
        // Arrange
        var provider = await ImportedAsync(PhoneChatWithAlex, "Alex.zip");

        // Act
        var review = (await provider.GetNextAuthProvider(File(PhoneChatWithAlex, "Alex.zip"), Cancellation))
            .Should().BeOfType<FileImportReviewAuthProvider>().Subject;

        // Assert
        review.Changes.Added.Should().BeEmpty();
        review.Changes.Updated.Should().BeEmpty();
        review.Changes.Removed.Should().BeEmpty();
        review.Changes.Unchanged.Should().Be(1);
    }

    [Fact]
    public async Task GetNextAuthProvider_AnotherChatsFile_AddsTheChat_AndLeavesTheFirst()
    {
        // Arrange
        var provider = await ImportedAsync(PhoneChatWithAlex, "Alex.zip");

        // Act
        var review = (await provider.GetNextAuthProvider(File(PhoneGroup, "Weekend hike.zip"), Cancellation))
            .Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);
        var conversations = await provider.GetUserConversations(Cancellation);

        // Assert
        review.Changes.Added.Should().ContainSingle().Which.Name.Should().Be("Weekend hike");
        review.Changes.Removed.Should().BeEmpty();
        conversations.Dialogs.Should().ContainSingle();
        conversations.Chats.Should().ContainSingle().Which.Title.Should().Be("Weekend hike");
        (await provider.GetUserInfo(Cancellation)).Id.Id.Should().Be(OstapAccountId, "the group's owner is the author the profile names");
    }

    private static byte[] ChatWith(string partner, string line) =>
        Archive(($"WhatsApp Chat with {partner}.txt", Utf8(Lines($"19.11.26, 20:21 - {partner}: {line}", "19.11.26, 20:22 - Ostap: hello"))));

    private static async Task ApplyAsync(WhatsAppDataProvider provider, byte[] content, string name)
    {
        var review = (await provider.GetNextAuthProvider(File(content, name), Cancellation)).Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        (await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation)).Should().BeOfType<FileImportedAuthProvider>();
    }

    private static async Task<List<string?>> TextsOfEveryChatAsync(WhatsAppDataProvider provider)
    {
        var texts = new List<string?>();
        foreach (var dialog in (await provider.GetUserConversations(Cancellation)).Dialogs)
        {
            var peer = new DtoInputPeer { Id = dialog.Id.Id, PeerType = DtoInputPeerType.User };
            texts.AddRange((await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = peer }, Cancellation)).Select(message => message.Text));
        }

        return texts;
    }

    [Theory]
    [InlineData(ExportCorpusKeys.Meta, false)]
    [InlineData(ExportCorpusKeys.Conversations, false)]
    [InlineData(ExportCorpusKeys.Conversations, true)]
    public async Task GetNextAuthProvider_AnApplyThatLosesTheChatsKeptForOneRead_FailsBeforeItsCommit_AndTheChatsStayAndTakeTheFileAfter(
        string lostRow, bool doesTheReadFail)
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await OpenAsync(cache);
        await FileImports.ImportedAsync(provider, File(ChatWith("Alex", "hi"), "Alex.zip"));
        await ApplyAsync(provider, ChatWith("Bob", "hey"), "Bob.zip");
        var rowsBefore = cache.Data.Keys.ToList();
        var review = (FileImportReviewAuthProvider)(await provider.GetNextAuthProvider(File(ChatWith("Carl", "yo"), "Carl.zip"), Cancellation))!;
        var lossesLeft = 1;
        bool LosesNow(string key)
        {
            if (key != lostRow || lossesLeft == 0)
                return false;

            lossesLeft--;
            return true;
        }

        cache.BeforeDataRead = key =>
        {
            if (doesTheReadFail && LosesNow(key))
                throw new IOException($"The row '{key}' cannot be read.");
        };
        cache.HidesData = key => !doesTheReadFail && LosesNow(key);

        // Act
        var apply = () => provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Assert
        await apply.Should().ThrowAsync<IOException>("a store that cannot give the chats kept is no session to start afresh in");
        cache.Data.Keys.Should().Equal(rowsBefore, "the rows the file was read into go with the apply that failed");
        var reopened = await OpenAsync(cache);
        (await TextsOfEveryChatAsync(reopened)).Should().BeEquivalentTo(["hello", "hi", "hello", "hey"]);
        await ApplyAsync(reopened, ChatWith("Carl", "yo"), "Carl.zip");
        (await TextsOfEveryChatAsync(reopened)).Should().BeEquivalentTo(["hello", "hi", "hello", "hey", "hello", "yo"]);
    }

    [Fact]
    public async Task GetNextAuthProvider_APhonesFileOfAWebAccount_NamesTheAccountByItsProfile_UnderTheSameId()
    {
        // Arrange
        var provider = await ImportedAsync(WebArchive(Lines("[11/19/26, 8:21:47 PM] Alex: hi", "[11/19/26, 8:21:48 PM] You: hello")), "Alex.zip");

        var phoneChatWithDaria = Archive(("WhatsApp Chat with Daria.txt", Utf8(Lines("19.11.26, 20:21 - Daria: hi", "19.11.26, 20:22 - Ostap: hello"))));

        // Act
        var review = (await provider.GetNextAuthProvider(File(phoneChatWithDaria, "Daria.zip"), Cancellation))
            .Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);
        var owner = await provider.GetUserInfo(Cancellation);

        // Assert
        review.Changes.Added.Should().ContainSingle();
        owner.Id.Id.Should().Be(WhatsAppAccount.WebOwnerId, "the messages the Web file wrote stay the owner's");
        owner.FullName.Should().Be("Ostap");
    }

    [Fact]
    public async Task GetNextAuthProvider_AChatOnlyThePartnerWroteInFirst_LeavesTheAccountToTheFirstFileThatTellsIt()
    {
        // Arrange — a chat with one person who alone wrote in it tells no owner, and there is no group to ask about.
        var provider = await ImportedAsync(AlexChat("19.11.26, 20:21 - Alex: hi", "19.11.26, 20:22 - Alex: are you there?"), "Alex.zip");
        var ownerBefore = await provider.GetUserInfo(Cancellation);
        var phoneChatWithDaria = Archive(("WhatsApp Chat with Daria.txt", Utf8(Lines("19.11.26, 20:21 - Daria: hi", "19.11.26, 20:22 - Ostap: hello"))));

        // Act
        var review = (await provider.GetNextAuthProvider(File(phoneChatWithDaria, "Daria.zip"), Cancellation))
            .Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);
        var owner = await provider.GetUserInfo(Cancellation);
        var withDaria = (await provider.GetUserConversations(Cancellation)).Dialogs.Single(dialog => dialog.Recipient?.FullName == "Daria");
        var messages = await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = new DtoInputPeer { Id = withDaria.Id.Id, PeerType = DtoInputPeerType.User } }, Cancellation);

        // Assert
        ownerBefore.Id.Id.Should().BeEmpty();
        owner.Id.Id.Should().Be(OstapAccountId);
        owner.FullName.Should().Be("Ostap");
        messages.Select(message => message.FromId).Should().Contain(OstapAccountId, "the owner's messages are the account's");
    }

    [Fact]
    public async Task GetNextAuthProvider_AnAuthorPickedInAWebGroupOfAnUnknownLanguage_IsNoProfilesName_SoAPhonesFileNamesTheAccount()
    {
        // Arrange — no list knows «Вы» as a word for "you", so the user is asked and picks it.
        var provider = await OpenAsync();
        var webGroup = WebArchive(Lines(
            "[11/19/26, 8:21:46 PM] Alex: hi",
            "[11/19/26, 8:21:47 PM] Daria: hello",
            "[11/19/26, 8:21:48 PM] Вы: hey"), markdown: "# WhatsApp Chat Export: Hike");
        var question = (await provider.GetNextAuthProvider(File(webGroup, "Hike.zip"), Cancellation))
            .Should().BeOfType<FileImportOwnerAuthProvider>().Subject;
        var you = question.Authors.Single(author => author.Name == "Вы");
        await provider.GetNextAuthProvider(question with { OwnerUserId = you.UserId }, Cancellation);
        var phoneChatWithDaria = Archive(("WhatsApp Chat with Daria.txt", Utf8(Lines("19.11.26, 20:21 - Daria: hi", "19.11.26, 20:22 - Ostap: hello"))));

        // Act
        var review = (await provider.GetNextAuthProvider(File(phoneChatWithDaria, "Daria.zip"), Cancellation))
            .Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);
        var owner = await provider.GetUserInfo(Cancellation);
        var withDaria = (await provider.GetUserConversations(Cancellation)).Dialogs.Single(dialog => dialog.Recipient?.FullName == "Daria");
        var messages = await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = new DtoInputPeer { Id = withDaria.Id.Id, PeerType = DtoInputPeerType.User } }, Cancellation);

        // Assert
        owner.Id.Id.Should().Be(you.UserId, "the group's rows are written under the picked author's id");
        owner.FullName.Should().Be("Ostap");
        messages.Select(message => message.FromId).Should().Contain(you.UserId, "both files write the owner's messages under one id");
    }

    [Fact]
    public async Task GetNextAuthProvider_AnAuthorPickedInAPhonesGroup_IsTheProfilesName_SoAPhonesFileOfAnotherProfileIsTurnedDown()
    {
        // Arrange — a phone calls its owner by the profile's name, so the author picked is the account's profile.
        var provider = await OpenAsync();
        var question = (FileImportOwnerAuthProvider)(await provider.GetNextAuthProvider(File(PhoneGroup, "Weekend hike.zip"), Cancellation))!;
        await provider.GetNextAuthProvider(question with { OwnerUserId = question.Authors.Single(author => author.Name == "Daria").UserId }, Cancellation);

        // Act
        var reading = () => provider.GetNextAuthProvider(File(PhoneChatWithAlex, "Alex.zip"), Cancellation);

        // Assert
        var rejection = (await reading.Should().ThrowAsync<FileImportRejectedException>()).Which;
        rejection.Reason.Should().Be(FileImportRejection.AnotherAccount);
        rejection.AccountName.Should().Be("Ostap");
        (await provider.GetUserInfo(Cancellation)).FullName.Should().Be("Daria");
    }

    [Fact]
    public async Task GetNextAuthProvider_AnAuthorPickedInAPhonesGroup_AndAPhonesFileOfThatProfile_WriteTheOwnersMessagesUnderOneId()
    {
        // Arrange
        var provider = await OpenAsync();
        var question = (FileImportOwnerAuthProvider)(await provider.GetNextAuthProvider(File(PhoneGroup, "Weekend hike.zip"), Cancellation))!;
        var daria = question.Authors.Single(author => author.Name == "Daria");
        await provider.GetNextAuthProvider(question with { OwnerUserId = daria.UserId }, Cancellation);
        var withAlex = AlexChat("19.11.26, 20:30 - Alex: hi", "19.11.26, 20:31 - Daria: hello");

        // Act
        var review = (await provider.GetNextAuthProvider(File(withAlex, "Alex.zip"), Cancellation))
            .Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);
        var conversations = await provider.GetUserConversations(Cancellation);
        var inGroup = await provider.GetRequestedMessages(
            new MessageDownloadParameters { InputPeer = new DtoInputPeer { Id = conversations.Chats.Single().Id, PeerType = DtoInputPeerType.Chat } }, Cancellation);
        var inChat = await provider.GetRequestedMessages(
            new MessageDownloadParameters { InputPeer = new DtoInputPeer { Id = conversations.Dialogs.Single().Id.Id, PeerType = DtoInputPeerType.User } }, Cancellation);

        // Assert
        review.Changes.Added.Should().ContainSingle();
        inGroup.Single(message => message.Text == "hello").FromId.Should().Be(daria.UserId);
        inChat.Single(message => message.Text == "hello").FromId.Should().Be(daria.UserId, "both files write the owner's messages under one id");
        (await provider.GetUserInfo(Cancellation)).Should().BeEquivalentTo(
            new { Id = new { Id = daria.UserId }, FirstName = "Daria" }, options => options.ExcludingMissingMembers());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetNextAuthProvider_AGroupChosenWithAChatThatTellsTheOwner_WritesTheOwnersMessagesUnderTheAccount_InEitherOrder(bool isGroupFirst)
    {
        // Arrange
        var provider = await OpenAsync();
        var group = Archive(("WhatsApp Chat with Weekend hike.txt", Utf8(Lines(
            "19.11.26, 20:21 - Alex: hi",
            "19.11.26, 20:22 - Ostap: hello",
            "19.11.26, 20:23 - Daria: hey"))));
        (string, byte[])[] files = isGroupFirst
            ? [("Weekend hike.zip", group), ("Alex.zip", PhoneChatWithAlex)]
            : [("Alex.zip", PhoneChatWithAlex), ("Weekend hike.zip", group)];

        // Act
        var imported = await provider.GetNextAuthProvider(new FileImportAuthProvider { Files = new InMemoryChosenFiles(files), TimeZone = TestTimeZones.Kyiv }, Cancellation);
        var groupId = (await provider.GetUserConversations(Cancellation)).Chats.Single().Id;
        var messages = await provider.GetRequestedMessages(
            new MessageDownloadParameters { InputPeer = new DtoInputPeer { Id = groupId, PeerType = DtoInputPeerType.Chat } }, Cancellation);

        // Assert
        imported.Should().BeOfType<FileImportedAuthProvider>("the chat with one person tells the owner of the group too")
            .Which.Summary.Should().BeEquivalentTo(new { PrivateChats = 1, Groups = 1 }, options => options.ExcludingMissingMembers());
        messages.Single(message => message.Text == "hello").FromId.Should().Be(OstapAccountId);
        (await provider.GetUserInfo(Cancellation)).Id.Id.Should().Be(OstapAccountId);
    }

    [Fact]
    public async Task GetNextAuthProvider_AWebChatChosenWithAPhonesChat_IsOneAccount_NamedByTheProfile()
    {
        // Arrange
        var provider = await OpenAsync();
        var webChat = WebArchive(Lines("[11/19/26, 8:21:47 PM] Alex: hi", "[11/19/26, 8:21:48 PM] You: hello"));
        var phoneChatWithDaria = Archive(("WhatsApp Chat with Daria.txt", Utf8(Lines("19.11.26, 20:21 - Daria: hi", "19.11.26, 20:22 - Ostap: hello"))));
        var files = new InMemoryChosenFiles(("Alex.zip", webChat), ("Daria.zip", phoneChatWithDaria));

        // Act
        var imported = await provider.GetNextAuthProvider(new FileImportAuthProvider { Files = files, TimeZone = TestTimeZones.Kyiv }, Cancellation);
        var owner = await provider.GetUserInfo(Cancellation);

        // Assert
        imported.Should().BeOfType<FileImportedAuthProvider>().Which.Summary.PrivateChats.Should().Be(2);
        imported.Should().BeOfType<FileImportedAuthProvider>().Which.Summary.LeftOut.Should().BeEmpty();
        owner.Id.Id.Should().Be(WhatsAppAccount.WebOwnerId, "the Web file wrote the owner's messages first");
        owner.FullName.Should().Be("Ostap");
    }

    [Fact]
    public async Task GetNextAuthProvider_APhonesFileOfAnotherProfile_IsTurnedDownWithItsName()
    {
        // Arrange
        var provider = await ImportedAsync(PhoneChatWithAlex, "Alex.zip");
        var stranger = AlexChat("19.11.26, 20:21 - Alex: hi", "19.11.26, 20:22 - Sam: hello");

        // Act
        var reading = () => provider.GetNextAuthProvider(File(stranger, "Alex.zip"), Cancellation);

        // Assert
        var rejection = (await reading.Should().ThrowAsync<FileImportRejectedException>()).Which;
        rejection.Reason.Should().Be(FileImportRejection.AnotherAccount);
        rejection.AccountName.Should().Be("Sam");
    }

    [Fact]
    public async Task GetNextAuthProvider_AFileThatIsNeitherAnArchiveNorText_IsOfAWrongType()
    {
        // Arrange
        byte[] backup = [0x00, 0x00, 0x01, 0x2A, 0x0A, 0x20, .. Enumerable.Range(0, 2000).Select(index => (byte)((index * 37) + 11))];

        // Act
        var rejection = await RejectionAsync(backup, "msgstore.db.crypt14");

        // Assert
        rejection.Reason.Should().Be(FileImportRejection.WrongFileType);
    }

    [Fact]
    public async Task GetNextAuthProvider_TextWithNoDates_IsNoWhatsAppExport()
    {
        // Act
        var rejection = await RejectionAsync(Utf8("Dear Alex,\nsee you on Sunday.\n"), "letter.txt");

        // Assert
        rejection.Reason.Should().Be(FileImportRejection.UnknownContent);
    }

    [Fact]
    public async Task GetNextAuthProvider_YearsOfAnotherCalendar_AreAnotherFormat()
    {
        // Act
        var rejection = await RejectionAsync(Utf8(Lines("19.11.2569, 20:21 - Alex: hi", "19.11.2569, 20:22 - Ostap: hello")), "Alex.txt");

        // Assert
        rejection.Reason.Should().Be(FileImportRejection.OtherExportFormat);
    }

    [Fact]
    public async Task GetNextAuthProvider_AnArchiveOfAnotherMessenger_SaysSo()
    {
        // Arrange
        var instagram = Archive(("your_instagram_activity/messages/inbox/alex_1/message_1.json", Utf8("{\"participants\":[],\"messages\":[]}")));

        // Act
        var rejection = await RejectionAsync(instagram, "instagram-alex.zip");

        // Assert
        rejection.Reason.Should().Be(FileImportRejection.OtherMessenger);
    }

    [Fact]
    public async Task GetNextAuthProvider_AnArchiveCutOff_IsDamaged()
    {
        // Arrange
        var archive = ZipArchives.BuildUnseekableFromBytes(CompressionLevel.Optimal, (AndroidTextName, Utf8(Lines(
            Enumerable.Range(0, 400).Select(index => $"19.11.26, 20:21 - Alex: message number {index} of a long chat").ToArray()))));

        // Act
        var rejection = await RejectionAsync(archive[..(archive.Length / 2)]);

        // Assert
        rejection.Reason.Should().Be(FileImportRejection.Damaged);
    }

    [Fact]
    public async Task GetNextAuthProvider_AChatOfOnlyWhatsAppsOwnLines_HasNothingToImport()
    {
        // Act
        var rejection = await RejectionAsync(AlexChat("19.11.26, 20:20 - Messages and calls are end-to-end encrypted."));

        // Assert
        rejection.Reason.Should().Be(FileImportRejection.NothingToImport);
        rejection.Contents!.IsSingleChat.Should().BeTrue();
    }

    [Fact]
    public async Task JoinAsync_AWebChatOfAPhonesAccount_IsTheChatAnUpdateOfTheAccountWouldMake()
    {
        // Arrange
        var webChat = WebArchive(Lines("[11/19/26, 8:21:47 PM] Lena: hi", "[11/19/26, 8:21:48 PM] You: hello"), markdown: "# WhatsApp Chat Export: Lena\n");
        var updated = await ImportedAsync(PhoneChatWithAlex, "Alex.zip");
        var review = (FileImportReviewAuthProvider)(await updated.GetNextAuthProvider(File(webChat, "Lena.zip"), Cancellation))!;
        await updated.GetNextAuthProvider(review with { Apply = true }, Cancellation);
        var earlier = new RecordingConversationProviderCache();
        await (await OpenAsync(earlier)).GetNextAuthProvider(File(PhoneChatWithAlex, "Alex.zip"), Cancellation);
        var signingIn = new RecordingConversationProviderCache();
        await (await OpenAsync(signingIn)).GetNextAuthProvider(File(webChat, "Lena.zip"), Cancellation);

        // Act
        var joined = await new WhatsAppProviderFactory().JoinAsync(signingIn, earlier, TestTimeZones.Kyiv, Cancellation);

        // Assert
        joined.Changes.Added.Should().ContainSingle().Which.Name.Should().Be("Lena");
        joined.Owner!.Id.Id.Should().Be(OstapAccountId);
        var expected = (await updated.GetUserConversations(Cancellation)).Dialogs.Single(dialog => dialog.Recipient!.FullName == "Lena");
        var actual = (await (await OpenAsync(earlier)).GetUserConversations(Cancellation)).Dialogs.Single(dialog => dialog.Recipient!.FullName == "Lena");
        actual.Should().BeEquivalentTo(expected, "the owner's messages are the account's whichever way the chat came");
    }

    [Fact]
    public async Task JoinAsync_AChatReadInAnotherZoneThanTheSessionShows_IsTheChatAnUpdateInTheSessionsZoneWouldMake()
    {
        // Arrange
        var daria = Archive(("WhatsApp Chat with Daria.txt", Utf8(Lines("19.11.26, 20:21 - Daria: hi", "19.11.26, 20:22 - Ostap: hello"))));
        var updated = await OpenAsync();
        await updated.GetNextAuthProvider(File(PhoneChatWithAlex, "Alex.zip") with { TimeZone = TimeZoneInfo.Utc }, Cancellation);
        var review = (FileImportReviewAuthProvider)(await updated.GetNextAuthProvider(File(daria, "Daria.zip") with { TimeZone = TimeZoneInfo.Utc }, Cancellation))!;
        await updated.GetNextAuthProvider(review with { Apply = true }, Cancellation);
        var earlier = new RecordingConversationProviderCache();
        await (await OpenAsync(earlier)).GetNextAuthProvider(File(PhoneChatWithAlex, "Alex.zip") with { TimeZone = TimeZoneInfo.Utc }, Cancellation);
        var signingIn = new RecordingConversationProviderCache();
        await (await OpenAsync(signingIn)).GetNextAuthProvider(File(daria, "Daria.zip"), Cancellation);

        // Act
        await new WhatsAppProviderFactory().JoinAsync(signingIn, earlier, TimeZoneInfo.Utc, Cancellation);

        // Assert
        var expected = (await updated.GetUserConversations(Cancellation)).Dialogs.Single(dialog => dialog.Recipient!.FullName == "Daria");
        var joined = await OpenAsync(earlier);
        var actual = (await joined.GetUserConversations(Cancellation)).Dialogs.Single(dialog => dialog.Recipient!.FullName == "Daria");
        actual.Should().BeEquivalentTo(expected, "the chat's times are read in the zone the session shows, whichever way the chat came");
        var messages = await joined.GetRequestedMessages(
            new MessageDownloadParameters { InputPeer = new DtoInputPeer { Id = actual.Id.Id, PeerType = DtoInputPeerType.User } }, Cancellation);
        messages.Select(message => message.Date.Hour).Should().AllBeEquivalentTo(20);
    }

    [Fact]
    public async Task ChangeZoneAsync_ChatsReadInAnotherZone_AreWhatReadingTheirFilesInTheNewOneMakes()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await ImportedInAsync(TestTimeZones.Kyiv, cache);
        var expectedCache = new RecordingConversationProviderCache();
        var expected = await ImportedInAsync(TimeZoneInfo.Utc, expectedCache);
        var before = await ChatsOfAsync(cache);

        // Act
        var changes = await provider.ChangeZoneAsync(TimeZoneInfo.Utc, Cancellation);

        // Assert
        changes.Updated.Should().HaveCount(2);
        (await provider.GetUserConversations(Cancellation)).Should().BeEquivalentTo(await expected.GetUserConversations(Cancellation));
        (await AllMessagesAsync(provider)).Should().BeEquivalentTo(
            await AllMessagesAsync(expected), options => options.ComparingByMembers<DtoMessage>().WithStrictOrdering());
        var after = await ChatsOfAsync(cache);
        after.Should().OnlyContain(chat => chat.TimeZone == TimeZoneInfo.Utc.Id);
        after.Select(chat => chat.ContentStamp).Should().NotIntersectWith(before.Select(chat => chat.ContentStamp))
            .And.BeEquivalentTo((await ChatsOfAsync(expectedCache)).Select(chat => chat.ContentStamp), "a file read in the new zone makes the same stamps");
        cache.Data.Keys.Should().HaveSameCount(expectedCache.Data.Keys, "the rows of the old times are gone");
    }

    [Fact]
    public async Task ChangeZoneAsync_ToTheZoneTheChatsWereReadIn_ChangesNoRow()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await ImportedInAsync(TestTimeZones.Kyiv, cache);
        var rows = cache.Data.ToDictionary(row => row.Key, row => row.Value.ToArray());

        // Act
        var changes = await provider.ChangeZoneAsync(TestTimeZones.Kyiv, Cancellation);

        // Assert
        changes.Updated.Should().BeEmpty();
        cache.Data.Should().BeEquivalentTo(rows);
    }

    [Fact]
    public async Task JoinAsync_OfAChatReadAnewWhoseMiddlePageCannotBeRead_StopsBeforeTheCommit_AndJoinsItWholeOnceItCan()
    {
        // Arrange — the chat is read in Kyiv and joins a session that shows UTC, so its 250 messages are written anew.
        var earlier = new RecordingConversationProviderCache();
        await (await OpenAsync(earlier)).GetNextAuthProvider(File(PhoneChatWithAlex, "Alex.zip") with { TimeZone = TimeZoneInfo.Utc }, Cancellation);
        var rows = earlier.Data.ToDictionary();
        var signingIn = new RecordingConversationProviderCache();
        await FileImports.ImportedAsync(await OpenAsync(signingIn), File(LongChatWithDaria, "Daria.zip"));
        signingIn.HidesData = IsMiddlePage;
        var factory = new WhatsAppProviderFactory();

        // Act
        var broken = await Record.ExceptionAsync(() => factory.JoinAsync(signingIn, earlier, TimeZoneInfo.Utc, Cancellation));
        var rowsAfterTheBrokenJoin = earlier.Data.ToDictionary();
        signingIn.HidesData = null;
        await factory.JoinAsync(signingIn, earlier, TimeZoneInfo.Utc, Cancellation);

        // Assert
        broken.Should().BeOfType<IOException>();
        rowsAfterTheBrokenJoin.Should().BeEquivalentTo(rows);
        (await DariaMessagesAsync(await OpenAsync(earlier))).Select(message => message.Date)
            .Should().Equal(LongChatTimes, "the file's times are the device's clock, and the session's is UTC");
    }

    [Fact]
    public async Task ChangeZoneAsync_OfAChatWhoseMiddlePageCannotBeRead_LeavesItAsItWas_AndChangesItWholeOnceItCan()
    {
        // Arrange
        var cache = new RecordingConversationProviderCache();
        var provider = await FileImports.ImportedAsync(await OpenAsync(cache), File(LongChatWithDaria, "Daria.zip"));
        var rows = cache.Data.ToDictionary(row => row.Key, row => row.Value.ToArray());
        cache.HidesData = IsMiddlePage;

        // Act
        var broken = await Record.ExceptionAsync(() => provider.ChangeZoneAsync(TimeZoneInfo.Utc, Cancellation));
        var rowsAfterTheBrokenChange = cache.Data.ToDictionary(row => row.Key, row => row.Value.ToArray());
        cache.HidesData = null;
        await provider.ChangeZoneAsync(TimeZoneInfo.Utc, Cancellation);

        // Assert
        broken.Should().BeOfType<IOException>();
        rowsAfterTheBrokenChange.Should().BeEquivalentTo(rows);
        (await DariaMessagesAsync(provider)).Select(message => message.Date).Should().Equal(LongChatTimes);
        (await DariaMessagesAsync(await OpenAsync(cache))).Select(message => message.Date).Should().Equal(LongChatTimes);
    }

    private static byte[] DariaChat(IEnumerable<int> minutes, Func<int, string>? textOf = null) => DariaChat(
    [
        .. minutes.Select(minute => string.Create(
            CultureInfo.InvariantCulture,
            $"19.11.26, {10 + (minute / 60):00}:{minute % 60:00} - {(minute % 2 == 0 ? "Daria" : "Ostap")}: {textOf?.Invoke(minute) ?? $"message {minute}"}")),
    ]);

    private static byte[] DariaChat(string[] lines) => Archive(("WhatsApp Chat with Daria.txt", Utf8(Lines(lines))));

    private static IEnumerable<(string Id, DateTime Date, string From, string? Text)> Told(IEnumerable<DtoMessage> messages) =>
        messages.Select(message => (message.MessageId, message.Date, message.FromId, message.Text));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetNextAuthProvider_TwoFilesThatEachHoldAStretchOfAChat_MakeTheChatAFileOfAllOfItWould_InEitherOrder(bool isEarlierFirst)
    {
        // Arrange
        var earlier = DariaChat(Enumerable.Range(0, 180));
        var later = DariaChat(Enumerable.Range(100, 150));
        var whole = await ImportedAsync(DariaChat(Enumerable.Range(0, 250)), "Daria.zip");
        var cache = new RecordingConversationProviderCache();
        var provider = await FileImports.ImportedAsync(await OpenAsync(cache), File(isEarlierFirst ? earlier : later, "Daria.zip"));

        // Act
        await ApplyAsync(provider, isEarlierFirst ? later : earlier, "Daria.zip");

        // Assert
        Told(await DariaMessagesAsync(provider)).Should().Equal(Told(await DariaMessagesAsync(whole)));
        (await provider.GetUserConversations(Cancellation)).Dialogs.Should().ContainSingle().Which.MessagesCount.Should().Be(250);
        cache.Data.Keys
            .Select(key => ExportCorpusKeys.TryParseChatRow(key, out var row) ? row.Chat.Token : null)
            .OfType<string>()
            .Distinct()
            .Should().ContainSingle("the rows of the files the chat was written from are let go");
    }

    [Fact]
    public async Task GetNextAuthProvider_AFileOfAChat_IsBelievedWithinItsOwnSpan_OverWhatWasKeptThere()
    {
        // Arrange — the later file no longer holds message 120 and words message 130 anew.
        var earlier = DariaChat(Enumerable.Range(0, 180));
        var later = DariaChat(Enumerable.Range(100, 150).Where(minute => minute != 120), minute => minute == 130 ? "said anew" : $"message {minute}");
        var provider = await ImportedAsync(earlier, "Daria.zip");

        // Act
        await ApplyAsync(provider, later, "Daria.zip");

        // Assert
        var texts = (await DariaMessagesAsync(provider)).Select(message => message.Text).ToList();
        texts.Should().HaveCount(249);
        texts.Take(100).Should().Equal(Enumerable.Range(0, 100).Select(minute => $"message {minute}"), "what was kept before the file's first message stays");
        texts.Should().NotContain("message 120").And.NotContain("message 130").And.Contain("said anew");
    }

    [Fact]
    public async Task GetNextAuthProvider_AFileThatCoversAllThatIsKeptOfItsChat_TakesTheChatsPlace()
    {
        // Arrange
        var whole = DariaChat(Enumerable.Range(0, 250), minute => $"new {minute}");
        var provider = await ImportedAsync(DariaChat(Enumerable.Range(50, 100)), "Daria.zip");

        // Act
        await ApplyAsync(provider, whole, "Daria.zip");

        // Assert
        (await DariaMessagesAsync(provider)).Select(message => message.Text).Should().Equal(Enumerable.Range(0, 250).Select(minute => $"new {minute}"));
    }

    [Theory]
    [InlineData(true, 250)]
    [InlineData(false, 150)]
    public async Task GetNextAuthProvider_AStretchReadInAnotherZone_JoinsTheChat_OnlyWhereTheZonesRulesAreTheSame(bool isOfTheSameRules, int expectedCount)
    {
        // Arrange
        var (zone, twin) = TestTimeZones.Twins;
        var provider = await FileImports.ImportedAsync(await OpenAsync(), File(DariaChat(Enumerable.Range(0, 180)), "Daria.zip") with { TimeZone = zone });
        var later = File(DariaChat(Enumerable.Range(100, 150)), "Daria.zip") with { TimeZone = isOfTheSameRules ? twin : TimeZoneInfo.Utc };

        // Act
        var review = (FileImportReviewAuthProvider)(await provider.GetNextAuthProvider(later, Cancellation))!;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Assert
        (await DariaMessagesAsync(provider)).Select(message => message.Text)
            .Should().Equal(Enumerable.Range(250 - expectedCount, expectedCount).Select(minute => $"message {minute}"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetNextAuthProvider_TwoStretchesCutInTheMiddleOfAMinute_LoseNoMessageOfIt_InEitherOrder(bool isEarlierFirst)
    {
        // Arrange — three messages a minute; the earlier file ends after the first of a minute, the later starts at the last of one.
        var lines = Enumerable.Range(0, 300)
            .Select(index => string.Create(CultureInfo.InvariantCulture, $"19.11.26, {10 + (index / 180):00}:{index / 3 % 60:00} - {(index % 2 == 0 ? "Daria" : "Ostap")}: message {index}"))
            .ToArray();
        var earlier = DariaChat(lines[..199]);
        var later = DariaChat(lines[101..]);
        var whole = await ImportedAsync(DariaChat(lines), "Daria.zip");
        var provider = await ImportedAsync(isEarlierFirst ? earlier : later, "Daria.zip");

        // Act
        await ApplyAsync(provider, isEarlierFirst ? later : earlier, "Daria.zip");

        // Assert
        Told(await DariaMessagesAsync(provider)).Should().Equal(Told(await DariaMessagesAsync(whole)));
    }

    [Fact]
    public async Task GetNextAuthProvider_AFileThatHoldsAsMuchOfItsFirstMinuteAsIsKept_IsBelievedInItToo()
    {
        // Arrange
        var earlier = AlexChat("19.11.26, 10:04 - Alex: before", "19.11.26, 10:05 - Ostap: as it was");
        var later = AlexChat("19.11.26, 10:05 - Ostap: said anew", "19.11.26, 10:06 - Alex: after");
        var provider = await ImportedAsync(earlier, "Alex.zip");

        // Act
        await ApplyAsync(provider, later, "Alex.zip");

        // Assert
        (await TextsOfEveryChatAsync(provider)).Should().BeEquivalentTo("before", "said anew", "after");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetNextAuthProvider_TwoStretchesThatTellSeconds_MeetWithinAMinute_AndLoseNoMessageOfIt(bool isEarlierFirst)
    {
        // Arrange — the later file starts at the second of two messages the earlier one wrote in one second.
        string[] lines =
        [
            "[11/19/26, 8:21:05 PM] Alex: one", "[11/19/26, 8:21:10 PM] Alex: two", "[11/19/26, 8:21:10 PM] Alex: three",
            "[11/19/26, 8:21:20 PM] Alex: four", "[11/19/26, 8:21:30 PM] Alex: five",
        ];
        var earlier = WebArchive(Lines(lines[..4]));
        var later = WebArchive(Lines(lines[2..]));
        var provider = await ImportedAsync(isEarlierFirst ? earlier : later, "Alex.zip");

        // Act
        await ApplyAsync(provider, isEarlierFirst ? later : earlier, "Alex.zip");

        // Assert
        (await TextsOfEveryChatAsync(provider)).Should().Equal(["five", "four", "three", "two", "one"], "a page comes newest first");
    }

    [Fact]
    public async Task GetNextAuthProvider_TwoStretchesOfAGroup_KeepEveryoneEitherFileNames()
    {
        // Arrange
        var earlier = Archive(("WhatsApp Chat with Weekend hike.txt", Utf8(Lines("19.11.26, 20:21 - Borys: first", "19.11.26, 20:22 - Ostap: second"))));
        var later = Archive(("WhatsApp Chat with Weekend hike.txt", Utf8(Lines("19.11.26, 20:30 - Alex: third", "19.11.26, 20:31 - Ostap: fourth"))));
        var cache = new RecordingConversationProviderCache();
        var provider = await FileImports.ImportedAsync(await OpenAsync(cache), File(PhoneChatWithAlex, "Alex.zip"));
        await ApplyAsync(provider, earlier, "Hike.zip");

        // Act
        await ApplyAsync(provider, later, "Hike.zip");

        // Assert
        var group = (await ChatsOfAsync(cache)).Single(chat => chat.Kind == ConversationKind.Group);
        var roster = await new ExportCorpusStore(cache).ReadRosterAsync(group.Key, Cancellation);
        roster.Users.Select(user => user.FullName).Should().Contain(["Borys", "Alex"]);
        var peer = new DtoInputPeer { Id = group.Id, PeerType = DtoInputPeerType.Chat };
        (await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = peer }, Cancellation))
            .Select(message => message.Text).Should().BeEquivalentTo("first", "second", "third", "fourth");
    }

    private static FileImportAuthProvider ChosenTogether(params (string Name, byte[] Content)[] files) =>
        new() { Files = new InMemoryChosenFiles(files), TimeZone = TestTimeZones.Kyiv };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetNextAuthProvider_TwoStretchesOfAChatChosenTogether_MakeTheChatTwoImportsOneAfterTheOtherWould_InEitherOrder(bool isEarlierFirst)
    {
        // Arrange
        var earlier = DariaChat(Enumerable.Range(0, 180));
        var later = DariaChat(Enumerable.Range(100, 150));
        var oneAfterTheOther = await ImportedAsync(isEarlierFirst ? earlier : later, "Daria.zip");
        await ApplyAsync(oneAfterTheOther, isEarlierFirst ? later : earlier, "Daria.zip");
        var provider = await OpenAsync();

        // Act
        var imported = await provider.GetNextAuthProvider(
            ChosenTogether(("Daria.zip", isEarlierFirst ? earlier : later), ("Daria (2).zip", isEarlierFirst ? later : earlier)), Cancellation);

        // Assert
        imported.Should().BeOfType<FileImportedAuthProvider>().Which.Summary.LeftOut.Should().BeEmpty();
        (await provider.GetUserConversations(Cancellation)).Dialogs.Should().ContainSingle().Which.MessagesCount.Should().Be(250);
        Told(await DariaMessagesAsync(provider)).Should().Equal(Told(await DariaMessagesAsync(oneAfterTheOther)));
    }

    [Fact]
    public async Task GetNextAuthProvider_TwoStretchesOfAChatChosenTogetherOverTheChatsKept_AreReviewedAsTheOneChatTheyAdd()
    {
        // Arrange
        var provider = await ImportedAsync(PhoneChatWithAlex, "Alex.zip");

        // Act
        var review = (await provider.GetNextAuthProvider(
                ChosenTogether(("Daria.zip", DariaChat(Enumerable.Range(100, 150))), ("Daria (2).zip", DariaChat(Enumerable.Range(0, 180)))), Cancellation))
            .Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Assert
        review.Summary.LeftOut.Should().BeEmpty();
        review.Changes.Added.Should().ContainSingle().Which.Name.Should().Be("Daria");
        review.Changes.Updated.Should().BeEmpty();
        (await DariaMessagesAsync(provider)).Should().HaveCount(250);
    }

    [Fact]
    public async Task GetNextAuthProvider_AGroupChosenTogetherWithAStretchOfItWithOneAuthorAndNoEvents_IsOneGroupOfAllTheirMessages()
    {
        // Arrange
        var provider = await ImportedAsync(PhoneChatWithAlex, "Alex.zip");
        var stretch = WeekendHike("19.11.26, 20:30 - Daria: later", "19.11.26, 20:31 - Daria: and later");

        // Act
        var review = (await provider.GetNextAuthProvider(ChosenTogether(("Weekend hike.zip", PhoneGroup), ("Weekend hike (2).zip", stretch)), Cancellation))
            .Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);
        var conversations = await provider.GetUserConversations(Cancellation);

        // Assert
        review.Summary.LeftOut.Should().BeEmpty();
        review.Changes.Added.Should().ContainSingle().Which.Name.Should().Be("Weekend hike");
        conversations.Dialogs.Should().ContainSingle("the chat with Alex alone");
        var group = conversations.Chats.Should().ContainSingle().Subject;
        (await TextsOfAsync(provider, group.Id, DtoInputPeerType.Chat)).OfType<string>().Should().ContainInOrder("hi", "hello", "later", "and later");
    }

    [Theory]
    [InlineData("WhatsApp Chat with Hike (1).txt", "WhatsApp Chat with Hike.txt")]
    [InlineData("WhatsApp Chat with Hike.txt", "WhatsApp Chat with Hike (1).txt")]
    public async Task GetNextAuthProvider_AGroupsTextDownloadedTwice_IsOneGroup_InEitherOrder(string first, string second)
    {
        // Arrange — a group's bare text, whose name is written only in the file's own.
        var provider = await ImportedAsync(PhoneChatWithAlex, "Alex.zip");
        var group = Utf8(Lines("19.11.26, 20:21 - Alex: hi", "19.11.26, 20:22 - Ostap: hello", "19.11.26, 20:23 - Daria: hey"));

        // Act
        var review = (await provider.GetNextAuthProvider(ChosenTogether((first, group), (second, group)), Cancellation))
            .Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);

        // Assert
        review.Summary.LeftOut.Should().BeEmpty();
        (await provider.GetUserConversations(Cancellation)).Chats.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Title = "Hike", MessagesCount = 3 }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task GetNextAuthProvider_AGroupsTextNamedAsACopy_WithNoOtherFileOfTheGroup_KeepsItsNumber_AndIsReadOnce()
    {
        // Arrange
        var provider = await ImportedAsync(PhoneChatWithAlex, "Alex.zip");
        var group = Utf8(Lines("19.11.26, 20:21 - Alex: hi", "19.11.26, 20:22 - Ostap: hello", "19.11.26, 20:23 - Daria: hey"));
        var files = new InMemoryChosenFiles(("WhatsApp Chat with Hike (1).txt", group), ("WhatsApp Chat with Chess.txt", group));

        // Act
        var review = await provider.GetNextAuthProvider(new FileImportAuthProvider { Files = files, TimeZone = TestTimeZones.Kyiv }, Cancellation);

        // Assert
        review.Should().BeOfType<FileImportReviewAuthProvider>().Which.Changes.Added.Select(chat => chat.Name).Should().Equal("Hike (1)", "Chess");
        files.Sent.Should().Equal(0, 1);
    }

    private static byte[] WeekendHike(params string[] lines) => Archive(("WhatsApp Chat with Weekend hike.txt", Utf8(Lines(lines))));

    private static byte[] ChatWithOneself(params string[] lines) => Archive(("WhatsApp Chat with +380 50 555 0100.txt", Utf8(Lines(lines))));

    private static async Task<List<string?>> TextsOfAsync(WhatsAppDataProvider provider, string id, DtoInputPeerType type) =>
    [
        .. (await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = new DtoInputPeer { Id = id, PeerType = type } }, Cancellation))
            .Select(message => message.Text)
            .Reverse(),
    ];

    [Fact]
    public async Task GetNextAuthProvider_AStretchOfAGroupWithOneAuthorAndNoEvents_UpdatesTheGroupKeptUnderItsName()
    {
        // Arrange
        var provider = await ImportedAsync(PhoneChatWithAlex, "Alex.zip");
        await ApplyAsync(provider, PhoneGroup, "Weekend hike.zip");

        // Act
        var review = (await provider.GetNextAuthProvider(
                File(WeekendHike("19.11.26, 20:30 - Daria: later", "19.11.26, 20:31 - Daria: and later"), "Weekend hike.zip"), Cancellation))
            .Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);
        var conversations = await provider.GetUserConversations(Cancellation);

        // Assert
        review.Changes.Added.Should().BeEmpty();
        review.Changes.Updated.Should().ContainSingle().Which.Name.Should().Be("Weekend hike");
        conversations.Dialogs.Should().ContainSingle("the chat with Alex alone");
        var group = conversations.Chats.Should().ContainSingle().Subject;
        (await TextsOfAsync(provider, group.Id, DtoInputPeerType.Chat)).OfType<string>().Should().ContainInOrder("hi", "hello", "later", "and later");
    }

    [Fact]
    public async Task GetNextAuthProvider_AStretchOfTheChatWithOneselfWithoutItsFirstLine_UpdatesTheChatWithOneself()
    {
        // Arrange
        var provider = await ImportedAsync(PhoneChatWithAlex, "Alex.zip");
        await ApplyAsync(
            provider,
            ChatWithOneself("19.11.26, 20:20 - Messages to yourself are end-to-end encrypted.", "19.11.26, 20:21 - Ostap: note"),
            "+380 50 555 0100.zip");

        // Act
        var review = (await provider.GetNextAuthProvider(File(ChatWithOneself("19.11.26, 20:30 - Ostap: later note"), "+380 50 555 0100.zip"), Cancellation))
            .Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);
        var dialogs = (await provider.GetUserConversations(Cancellation)).Dialogs;

        // Assert
        review.Changes.Added.Should().BeEmpty();
        review.Changes.Updated.Should().ContainSingle();
        dialogs.Select(dialog => dialog.Id.Id).Should().BeEquivalentTo([AlexId, OstapAccountId]);
        (await TextsOfAsync(provider, OstapAccountId, DtoInputPeerType.User)).Should().Equal("note", "later note");
    }

    [Fact]
    public async Task GetNextAuthProvider_AChatWithAPersonNamedAsAGroupKept_ThatTellsItIsWithOnePerson_IsAChatOfItsOwn()
    {
        // Arrange
        var provider = await ImportedAsync(PhoneChatWithAlex, "Alex.zip");
        await ApplyAsync(provider, PhoneGroup, "Weekend hike.zip");
        var groupBefore = (await provider.GetUserConversations(Cancellation)).Chats.Single();

        // Act
        var review = (await provider.GetNextAuthProvider(
                File(WeekendHike("19.11.26, 20:30 - Weekend hike: hi", "19.11.26, 20:31 - Ostap: hello"), "Weekend hike.zip"), Cancellation))
            .Should().BeOfType<FileImportReviewAuthProvider>().Subject;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);
        var conversations = await provider.GetUserConversations(Cancellation);

        // Assert
        review.Changes.Added.Should().ContainSingle();
        review.Changes.Updated.Should().BeEmpty();
        conversations.Dialogs.Should().HaveCount(2);
        conversations.Chats.Should().ContainSingle().Which.MessagesCount.Should().Be(groupBefore.MessagesCount);
    }

    private const int LongChatMessages = 250;

    private static readonly byte[] LongChatWithDaria = Archive(("WhatsApp Chat with Daria.txt", Utf8(Lines(
    [
        .. Enumerable.Range(0, LongChatMessages).Select(minute => string.Create(
            CultureInfo.InvariantCulture, $"19.11.26, {10 + (minute / 60):00}:{minute % 60:00} - {(minute % 2 == 0 ? "Daria" : "Ostap")}: message {minute}")),
    ]))));

    // As read in UTC: a minute apart from 10:00.
    private static IEnumerable<DateTime> LongChatTimes =>
        Enumerable.Range(0, LongChatMessages).Select(minute => new DateTime(2026, 11, 19, 10, 0, 0, DateTimeKind.Utc).AddMinutes(minute));

    // A chat of 250 messages takes three pages.
    private static bool IsMiddlePage(string key) => key.Contains(":page:", StringComparison.Ordinal) && key.EndsWith(":1", StringComparison.Ordinal);

    /// <summary>Oldest first, paged as the app pages a chat.</summary>
    private static async Task<List<DtoMessage>> DariaMessagesAsync(WhatsAppDataProvider provider)
    {
        var daria = (await provider.GetUserConversations(Cancellation)).Dialogs.Single(dialog => dialog.Recipient!.FullName == "Daria");
        var peer = new DtoInputPeer { Id = daria.Id.Id, PeerType = DtoInputPeerType.User };
        var messages = new List<DtoMessage>();
        for (var offset = 0; ; offset += ProviderLimits.MessagePageSize)
        {
            var page = await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = peer, Offset = offset }, Cancellation);
            if (page.Count == 0)
                break;

            messages.AddRange(page);
        }

        messages.Reverse();
        return messages;
    }

    private static async Task<WhatsAppDataProvider> ImportedInAsync(TimeZoneInfo zone, RecordingConversationProviderCache? cache = null)
    {
        var provider = await FileImports.ImportedAsync(await OpenAsync(cache), File(PhoneChatWithAlex, "Alex.zip") with { TimeZone = zone });
        var review = (FileImportReviewAuthProvider)(await provider.GetNextAuthProvider(File(WebGroupOfEveryKind, "Hike.zip") with { TimeZone = zone }, Cancellation))!;
        await provider.GetNextAuthProvider(review with { Apply = true }, Cancellation);
        return provider;
    }

    private static async Task<IReadOnlyList<ExportCorpusChat>> ChatsOfAsync(RecordingConversationProviderCache cache) =>
        (await new ExportCorpusStore(cache).ReadMetaAsync(Cancellation))!.Chats!;

    private static async Task<List<DtoMessage>> AllMessagesAsync(WhatsAppDataProvider provider)
    {
        var conversations = await provider.GetUserConversations(Cancellation);
        IEnumerable<DtoInputPeer> peers =
        [
            .. conversations.Dialogs.Select(dialog => new DtoInputPeer { Id = dialog.Id.Id, PeerType = DtoInputPeerType.User }),
            .. conversations.Chats.Select(chat => new DtoInputPeer { Id = chat.Id, PeerType = DtoInputPeerType.Chat }),
        ];

        var messages = new List<DtoMessage>();
        foreach (var peer in peers)
            messages.AddRange(await provider.GetRequestedMessages(new MessageDownloadParameters { InputPeer = peer }, Cancellation));

        return messages;
    }
}
