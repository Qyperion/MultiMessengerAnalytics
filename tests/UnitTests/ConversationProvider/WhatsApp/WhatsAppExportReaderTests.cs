using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Mapping;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp.Reading;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp.WhatsAppFiles;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.WhatsApp;

public class WhatsAppExportReaderTests
{
    private static readonly string AlexId = ExportIds.Of("Alex");
    private static readonly string OstapId = ExportIds.Of("Ostap");
    private static readonly string OstapAccountId = WhatsAppAccount.IdOfProfile("Ostap");

    private static readonly DtoUser PhoneOwner = ExportUsers.OfDisplayName(OstapAccountId, "Ostap");

    [Fact]
    public async Task ReadAsync_PhoneChat_WritesOneChatWithThePersonItIsNamedAfter_InTheSessionsZone()
    {
        // Arrange
        var text = Lines(
            "19.11.26, 20:20 - Messages and calls are end-to-end encrypted. Tap to learn more.",
            "19.11.26, 20:21 - Alex: hi",
            "19.11.26, 20:21 - Ostap: hello",
            "19.11.26, 20:22 - Ostap: IMG-20261119-WA0001.jpg (file attached)");
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await ReadAsync(Archive((AndroidTextName, Utf8(text))), "Alex.zip", sink);

        // Assert
        var (kind, id, messages) = sink.Started.Should().ContainSingle().Subject;
        kind.Should().Be(ConversationKind.Private);
        id.Should().Be(AlexId);
        var minute = new DateTimeOffset(2026, 11, 19, 18, 21, 0, TimeSpan.Zero).ToUnixTimeSeconds();
        messages.Select(message => (message.MessageId, message.FromId)).Should().Equal(
            ($"{minute * 1000}", AlexId), ($"{(minute * 1000) + 1}", OstapAccountId), ($"{(minute + 60) * 1000}", OstapAccountId));
        messages[0].Date.Should().Be(new DateTime(2026, 11, 19, 18, 21, 0, DateTimeKind.Utc));
        messages[2].Media.Should().BeEquivalentTo(new { Type = DtoMediaType.Photo, FileName = "IMG-20261119-WA0001.jpg", Size = 0L });

        var conversation = sink.Completed.Should().ContainSingle().Subject;
        conversation.Dialog!.Recipient!.Id.Id.Should().Be(AlexId);
        conversation.Dialog.LastMessageId.Should().Be($"{(minute + 60) * 1000}");
        conversation.Dialog.Data.Should().Be(
            ProviderData.Albums | ProviderData.Edits | ProviderData.Formatting, "Android's times stop at the minute, its chats tell no replies, and the file is in English");
        conversation.MessagesByParticipant.Should().Equal(new Dictionary<string, int> { [AlexId] = 1, [OstapAccountId] = 2 });

        summary.Should().BeEquivalentTo(new
        {
            PrivateChats = 1,
            Messages = 3L,
            IsSingleChat = true,
            Part = 0,
            ServiceLines = 1,
            IsOwnerDerived = false,
            AuthorsGoByProfileNames = true,
            LatestMessageDate = new DateTime(2026, 11, 19, 18, 22, 0, DateTimeKind.Utc),
        }, options => options.ExcludingMissingMembers());
        summary.Owner!.Id.Id.Should().Be(OstapAccountId);
    }

    [Theory]
    [InlineData(false, "WhatsApp Chat with Alex (1).txt", "WhatsApp Chat with Alex (1).txt")]
    [InlineData(true, "WhatsApp Chat - Alex/_chat.txt", "WhatsApp Chat - Alex.zip")]
    [InlineData(true, "_chat (1).txt", "_chat (1).txt")]
    public async Task ReadAsync_FileNamedAsACopyOrPackedWithItsFolder_IsTheSameChatWithThePerson(bool isIPhone, string textName, string uploadedName)
    {
        // Arrange
        var text = isIPhone
            ? IPhoneLines($"{IPhoneDate}Alex: {Lrm}Messages and calls are end-to-end encrypted.", $"{IPhoneDate}Alex: hi", $"{IPhoneDate}Ostap: hello")
            : Lines($"{AndroidDate}Alex: hi", $"{AndroidDate}Ostap: hello");
        var sink = new RecordingCorpusSink();

        // Act
        await ReadAsync(uploadedName.EndsWith(".zip", StringComparison.Ordinal) ? Archive((textName, Utf8(text))) : Utf8(text), uploadedName, sink);

        // Assert
        var (kind, id, _) = sink.Started.Should().ContainSingle().Subject;
        kind.Should().Be(ConversationKind.Private);
        id.Should().Be(AlexId);
    }

    [Fact]
    public async Task ReadAsync_WebGroup_CountsWhatItPassesOver_AndWritesNothingTheProfileDoesNotList()
    {
        // Arrange
        var text = Lines(
            "Some earlier messages may not be available.",
            "Messages and calls are end-to-end encrypted.",
            "[11/19/26, 8:21:47 PM] - You added Daria",
            "[11/19/26, 8:21:48 PM] Alex: [Forwarded] look at this <This message was edited>",
            "[11/19/26, 8:21:49 PM] Daria: <2 photos (album)>",
            "[11/19/26, 8:21:49 PM] Daria: <image omitted> the lake",
            "[11/19/26, 8:21:50 PM] Daria: <voice message omitted>",
            "[11/19/26, 8:21:51 PM] Ви: <video message omitted>",
            "[11/19/26, 8:21:52 PM] Alex: You deleted this message",
            "[11/19/26, 8:21:53 PM] - [Call]");
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await ReadAsync(WebArchive(text, "# WhatsApp Chat Export: Weekend hike\n"), "Weekend hike.zip", sink);

        // Assert
        var (kind, id, corpus) = sink.Started.Should().ContainSingle().Subject;
        kind.Should().Be(ConversationKind.Group);
        id.Should().Be(ExportIds.Of("Weekend hike"));
        corpus[0].Should().BeEquivalentTo(
            new { FromId = string.Empty, ServiceAction = new { Type = DtoMembershipEventType.Joined, AffectedUserIds = new[] { ExportIds.Of("Daria") }, ActorUserId = WhatsAppAccount.WebOwnerId } },
            options => options.ExcludingMissingMembers(), "an English chat tells its group's events");
        corpus[^1].Should().BeEquivalentTo(
            new { FromId = string.Empty, ServiceEvent = new { Kind = DtoServiceEventKind.MessageUnsent, ActorUserId = AlexId } },
            options => options.ExcludingMissingMembers(), "a message deleted for everyone stays as who deleted it");
        var messages = corpus.Skip(1).SkipLast(1).ToList();
        messages.Select(message => message.Media.Type).Should().Equal(DtoMediaType.None, DtoMediaType.Photo, DtoMediaType.VoiceMsg, DtoMediaType.Video);
        messages[0].Text.Should().Be("look at this");
        messages[1].Text.Should().Be("the lake");
        messages[0].ForwardInfo.Should().BeEquivalentTo(new { SourceUserId = string.Empty, SourceName = string.Empty, OriginalDate = default(DateTime) },
            options => options.ExcludingMissingMembers(), "Web marks a forward with neither its source nor its date");
        messages.Skip(1).Should().OnlyContain(message => message.ForwardInfo == null);
        messages.Should().OnlyContain(message => message.EditDate == null && message.ReplyToMessageId == null
            && message.Reactions!.Count == 0 && message.Entities!.Count == 0 && message.ServiceAction == null && message.Media.Size == 0);
        messages[3].FromId.Should().Be(WhatsAppAccount.WebOwnerId);

        sink.Completed.Single().Chat!.Should().BeEquivalentTo(new { Title = "Weekend hike", MembersCount = 3 }, options => options.ExcludingMissingMembers());
        sink.Completed.Single().Chat!.Data.Should().Be(
            ProviderData.Seconds | ProviderData.Albums | ProviderData.Forwards | ProviderData.MemberEvents,
            "its chat.md does not mirror the text, and it is in English");
        summary.Should().BeEquivalentTo(new
        {
            Groups = 1,
            Messages = 6L,
            ServiceLines = 3,
            UnreadCalls = 1,
            GroupsWithUnreadMemberEvents = 0,
            UnsentMessages = 1,
            TruncatedChats = 1,
            IsOwnerDerived = true,
            AuthorsGoByProfileNames = false,
        }, options => options.ExcludingMissingMembers());
        summary.Owner!.Id.Id.Should().Be(WhatsAppAccount.WebOwnerId);
    }

    public static TheoryData<string, byte[]> EnglishGroupsOfEverySource => new()
    {
        {
            "Android", Archive(("WhatsApp Chat with Weekend hike.txt", Utf8(Lines(
                "19.11.26, 20:20 - Messages and calls are end-to-end encrypted. Tap to learn more.",
                "19.11.26, 20:21 - Alex: hi",
                "19.11.26, 20:22 - Daria joined using this group's invite link",
                "19.11.26, 20:23 - Daria: hello",
                "19.11.26, 20:24 - Alex added Ostap and Yarema",
                "19.11.26, 20:25 - Alex removed Ostap",
                "19.11.26, 20:26 - Daria left"))))
        },
        {
            "iPhone", Archive(("_chat.txt", Utf8(IPhoneLines(
                $"[19.11.26, 20:20:00] Weekend hike: {Lrm}Messages and calls are end-to-end encrypted. Only people in this chat can read, listen to, or share them.",
                "[19.11.26, 20:21:00] Alex: hi",
                $"[19.11.26, 20:22:00] Daria: {Lrm}Daria joined using a group link.",
                "[19.11.26, 20:23:00] Daria: hello",
                $"[19.11.26, 20:24:00] Weekend hike: {Lrm}Alex added Ostap and Yarema",
                $"[19.11.26, 20:25:00] Ostap: {Lrm}Alex removed Ostap",
                $"[19.11.26, 20:26:00] Daria: {Lrm}Daria left"))))
        },
        {
            "Web", WebArchive(Lines(
                "Messages and calls are end-to-end encrypted. No one outside of this chat, not even WhatsApp, can read or listen to them.",
                "[11/19/26, 8:20:00 PM] - Messages and calls are end-to-end encrypted. No one outside of this chat, not even WhatsApp, can read or listen to them. Tap to learn more.",
                "[11/19/26, 8:21:00 PM] Alex: hi",
                "[11/19/26, 8:22:00 PM] - Daria joined via invite link",
                "[11/19/26, 8:23:00 PM] Daria: hello",
                "[11/19/26, 8:24:00 PM] - Alex added Ostap and Yarema",
                "[11/19/26, 8:25:00 PM] - Alex removed Ostap",
                "[11/19/26, 8:26:00 PM] - Daria left"), "# WhatsApp Chat Export: Weekend hike\n")
        },
    };

    [Theory]
    [MemberData(nameof(EnglishGroupsOfEverySource))]
    public async Task ReadAsync_EnglishGroupOfAnySource_TellsWhoJoinedAndLeft_WithThePeopleOnlyItsEventsName(string source, byte[] file)
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        string alexId = ExportIds.Of("Alex"), dariaId = ExportIds.Of("Daria"), ostapId = ExportIds.Of("Ostap"), yaremaId = ExportIds.Of("Yarema");

        // Act
        var summary = await ReadAsync(file, "Weekend hike.zip", sink, sessionOwner: WhatsAppAccount.WebOwner);

        // Assert
        var events = sink.Started.Single().Messages.Where(message => message.ServiceAction is not null).ToList();
        events.Select(message => (message.ServiceAction!.Type, string.Join(",", message.ServiceAction.AffectedUserIds!), message.ServiceAction.ActorUserId))
            .Should().Equal(
                [
                    (DtoMembershipEventType.Joined, dariaId, dariaId),
                    (DtoMembershipEventType.Joined, $"{ostapId},{yaremaId}", alexId),
                    (DtoMembershipEventType.Left, ostapId, alexId),
                    (DtoMembershipEventType.Left, dariaId, dariaId),
                ],
                "{0} names each change's members and who made it", source);
        events.Should().OnlyContain(message => message.FromId.Length == 0, "an event is no member's message");
        events.Select(message => message.Date.Minute).Should().Equal(22, 24, 25, 26);

        var conversation = sink.Completed.Single();
        conversation.Chat!.Data!.Value.Should().HaveFlag(ProviderData.MemberEvents);
        conversation.Participants.Select(user => user.FullName).Should().Equal("Alex", "Daria", "Ostap", "Yarema");
        conversation.MessagesByParticipant.Keys.Should().BeEquivalentTo([alexId, dariaId], "the people only its events name wrote nothing");
        summary.Messages.Should().Be(6);
        summary.GroupsWithUnreadMemberEvents.Should().Be(0);
    }

    [Fact]
    public async Task ReadAsync_GroupWhoseEventsNameAnAuthorWithACommaOrNoOneKnown_AddsNoMemberOfTheirWords()
    {
        // Arrange
        var text = Lines(
            "Messages and calls are end-to-end encrypted.",
            "[11/19/26, 8:20:00 PM] - Someone added Daria",
            "[11/19/26, 8:21:00 PM] Alex: hi",
            "[11/19/26, 8:22:00 PM] Іван, сантехнік: hello",
            "[11/19/26, 8:23:00 PM] - Іван, сантехнік left");
        var sink = new RecordingCorpusSink();

        // Act
        await ReadAsync(WebArchive(text, "# WhatsApp Chat Export: Weekend hike\n"), "Weekend hike.zip", sink, sessionOwner: WhatsAppAccount.WebOwner);

        // Assert
        sink.Completed.Single().Participants.Select(user => user.FullName).Should().Equal("Alex", "Іван, сантехнік", "Daria");
        string plumberId = ExportIds.Of("Іван, сантехнік"), dariaId = ExportIds.Of("Daria");
        sink.Started.Single().Messages.Select(message => message.ServiceAction).OfType<DtoServiceAction>()
            .Select(action => (action.Type, action.AffectedUserIds!.Single(), action.ActorUserId)).Should().Equal(
                (DtoMembershipEventType.Joined, dariaId, string.Empty), (DtoMembershipEventType.Left, plumberId, plumberId));
    }

    [Fact]
    public async Task ReadAsync_GroupInALanguageWhoseEventsAreNotAllKnown_TellsNoEvents_CountsTheirLines_AndTheGroupAsOneWhoseEventsAreUnread()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var text = Lines(
            "19.11.26, 20:20 - Повідомлення та дзвінки захищено наскрізним шифруванням.",
            "19.11.26, 20:21 - Ви створили цю групу",
            "19.11.26, 20:22 - Додано Daria",
            "19.11.26, 20:23 - Alex: hi",
            "19.11.26, 20:24 - Daria: hello");

        // Act
        var summary = await ReadAsync(Archive((AndroidTextName, Utf8(text))), "Weekend hike.zip", sink, sessionOwner: WhatsAppAccount.WebOwner);

        // Assert
        sink.Completed.Single().Chat!.Data!.Value.Should().NotHaveFlag(ProviderData.MemberEvents, "a leave in words no list knows would keep the member forever");
        sink.Started.Single().Messages.Should().OnlyContain(message => message.ServiceAction == null);
        summary.Should().BeEquivalentTo(new { ServiceLines = 3, GroupsWithUnreadMemberEvents = 1, UnreadCalls = 0 }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task ReadAsync_WebChatInEnglish_ReadsEveryMarkerOfWebsOwn_AndCountsNoneAsUnknown()
    {
        // Arrange
        var text = Lines(
            "Messages and calls are end-to-end encrypted. No one outside of this chat, not even WhatsApp, can read or listen to them.",
            "[11/19/26, 8:21:47 PM] - You created the group",
            "[11/19/26, 8:21:48 PM] Daria: <album message>",
            "[11/19/26, 8:21:48 PM] Daria: <image omitted> the lake",
            "[11/19/26, 8:21:48 PM] Daria: <image omitted>",
            "[11/19/26, 8:21:48 PM] Daria: <image omitted>",
            "[11/19/26, 8:21:50 PM] Alex: This message was deleted",
            "[11/19/26, 8:21:51 PM] You: This message was deleted by an admin",
            "[11/19/26, 8:21:52 PM] Alex: Location: 50.35, 30.92 - https://maps.google.com/?q=50.35,30.92",
            "[11/19/26, 8:21:53 PM] Daria: <Contact card omitted>",
            "[11/19/26, 8:21:54 PM] Alex: 2 contacts shared",
            "[11/19/26, 8:21:55 PM] You: <media omitted>",
            "[11/19/26, 8:21:56 PM] Daria: <event_creation message>",
            "[11/19/26, 8:21:57 PM] Alex: <This message could not be exported>",
            "[11/19/26, 8:21:58 PM] - Daria's security code changed. Tap to learn more.");
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await ReadAsync(WebArchive(text, "# WhatsApp Chat Export: Weekend hike\n"), "Weekend hike.zip", sink);

        // Assert
        var messages = sink.Started.Single().Messages.Where(message => message.ServiceEvent is null).ToList();
        messages.Select(message => message.Media.Type).Should().Equal(
            DtoMediaType.Photo, DtoMediaType.Photo, DtoMediaType.Photo, DtoMediaType.Geo, DtoMediaType.Contact, DtoMediaType.Contact,
            DtoMediaType.Other, DtoMediaType.Other, DtoMediaType.Other);
        messages.Take(3).Select(message => message.GroupedId).Should().AllBe(messages[0].MessageId, "the photos after an album's line are its own");
        messages.Should().OnlyContain(message => message.Text == null || message.Text == "the lake");
        summary.Should().BeEquivalentTo(new
        {
            Groups = 1,
            UnsentMessages = 1,
            AdminDeletedMessages = 1,
            ServiceLines = 3,
            UnknownMarkerMessages = 0,
        }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task ReadAsync_WebGroupInUkrainian_TellsWhoCameAndLeft()
    {
        // Arrange
        var text = Lines(
            "Повідомлення й дзвінки захищено наскрізним шифруванням.",
            "[11/19/26, 8:21:47 PM] - Alex створює групу",
            "[11/19/26, 8:21:48 PM] - Alex додає Daria та Petro",
            "[11/19/26, 8:21:49 PM] Daria: hi",
            "[11/19/26, 8:21:50 PM] Ви: hello",
            "[11/19/26, 8:21:51 PM] - Petro вийшли",
            "[11/19/26, 8:21:52 PM] - Alex вилучає Daria");
        var sink = new RecordingCorpusSink();

        // Act
        await ReadAsync(WebArchive(text, "# Експорт бесіди WhatsApp: Weekend hike\n"), "Weekend hike.zip", sink);

        // Assert
        sink.Completed.Single().Chat!.Data!.Value.Should().HaveFlag(ProviderData.MemberEvents);
        sink.Started.Single().Messages.Select(message => message.ServiceAction).OfType<DtoServiceAction>()
            .Select(action => (action.Type, action.AffectedUserIds?.Count)).Should().Equal(
                (DtoMembershipEventType.Joined, 2), (DtoMembershipEventType.Left, 1), (DtoMembershipEventType.Left, 1));
    }

    [Fact]
    public async Task ReadAsync_ChatWithOneself_IsTheChatWithOneself_UnderTheSessionsOwner()
    {
        // Arrange
        var text = Lines("19.11.26, 20:20 - Messages to yourself are end-to-end encrypted.", "19.11.26, 20:21 - Ostap: note");
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await ReadAsync(Archive(("WhatsApp Chat with +380 50 555 0100.txt", Utf8(text))), "+380 50 555 0100.zip", sink, WhatsAppAccount.WebOwner);

        // Assert
        sink.Started.Single().Id.Should().Be(WhatsAppAccount.WebOwnerId);
        sink.Completed.Single().Dialog!.Recipient!.FullName.Should().Be("Ostap");
        summary.HasSavedMessages.Should().BeTrue();
        summary.Owner.Should().BeEquivalentTo(ExportUsers.OfDisplayName(WhatsAppAccount.WebOwnerId, "Ostap"));
        summary.IsOwnerDerived.Should().BeFalse();
    }

    [Theory]
    [InlineData("3/10/26, 10:00 - Alex: hi", "3/11/26, 10:00 - Ostap: hello", 1)]
    [InlineData("3/10/26, 10:00 - Alex: hi", "3/13/26, 10:00 - Ostap: hello", 0)]
    public async Task ReadAsync_DatesThatReadInOrderBothWays_AreCountedAsAGuessedOrder(string first, string second, int guessed)
    {
        // Arrange
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await ReadAsync(Utf8(Lines(first, second)), "WhatsApp Chat with Alex.txt", sink);

        // Assert
        summary.GuessedDateOrderChats.Should().Be(guessed);
    }

    [Fact]
    public async Task ReadAsync_MessagesThatCameLate_KeepTheirTimes_AndTakeIdsAfterTheChatsLast()
    {
        // Arrange
        var text = Lines("19.11.26, 20:30 - Alex: later", "19.11.26, 20:10 - Ostap: earlier", "19.11.26, 20:31 - Alex: after");
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await ReadAsync(Utf8(text), "WhatsApp Chat with Alex.txt", sink);

        // Assert
        var messages = sink.Started.Single().Messages;
        messages.Select(message => long.Parse(message.MessageId, CultureInfo.InvariantCulture)).Should().BeInAscendingOrder();
        messages[1].Date.Should().Be(new DateTime(2026, 11, 19, 18, 10, 0, DateTimeKind.Utc));
        summary.LatestMessageDate.Should().Be(new DateTime(2026, 11, 19, 18, 31, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task ReadAsync_GroupOfTheFirstFileNoAuthorTellsTheOwnerOf_LeavesTheOwnerToTheQuestion()
    {
        // Arrange
        var text = Lines("19.11.26, 20:20 - Ostap added Alex", "19.11.26, 20:21 - Alex: hi", "19.11.26, 20:22 - Ostap: hello");
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await ReadAsync(Utf8(text), "Weekend hike.txt", sink);

        // Assert
        summary.Owner.Should().BeNull();
        sink.Completed.Single().Participants.Select(user => user.Id.Id).Should().Equal(AlexId, OstapId);
    }

    [Fact]
    public async Task ReadAsync_GroupOfALaterFileNoAuthorTellsTheOwnerOf_NamesNoOwner()
    {
        // Arrange
        var text = Lines("19.11.26, 20:20 - Petro added Alex", "19.11.26, 20:21 - Alex: hi", "19.11.26, 20:22 - Petro: hello");
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await ReadAsync(Utf8(text), "Weekend hike.txt", sink, PhoneOwner);

        // Assert
        summary.Owner.Should().BeNull();
    }

    [Fact]
    public async Task ReadAsync_MarkersOfAnUnknownLanguage_AreKeptAsText_AndCountedWithTheirWords()
    {
        // Arrange
        var text = Lines("19.11.26, 20:21 - Ostap: <Multimedia omessi>", "19.11.26, 20:22 - Ostap: <Multimedia omessi>", "19.11.26, 20:23 - Alex: ciao");
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await ReadAsync(Utf8(text), "Alex.txt", sink);

        // Assert
        sink.Started.Single().Messages[0].Text.Should().Be("<Multimedia omessi>");
        summary.UnknownMarkerMessages.Should().Be(2);
        summary.UnknownMessageTypes.Should().Equal("<Multimedia omessi>");
        ExportUnknowns.Of([summary]).Should().Be("message types <Multimedia omessi>");
    }

    [Fact]
    public async Task ReadAsync_WordsSomeoneTypedInAngleBrackets_AreCounted_ButNeitherShownNorLogged()
    {
        // Arrange
        var text = Lines("19.11.26, 20:21 - Ostap: <my locker code is 4417>", "19.11.26, 20:22 - Alex: <do not tell Daria>", "19.11.26, 20:23 - Alex: ok");

        // Act
        var summary = await ReadAsync(Utf8(text), "Alex.txt", new RecordingCorpusSink());

        // Assert
        summary.UnknownMarkerMessages.Should().Be(2);
        WhatsAppSummaryWording.Of(summary).CutShort.Should().ContainSingle(cut => cut.Count == 2).Which.Reason.Should().NotContainAny("locker", "Daria");
        ExportUnknowns.Of([summary]).Should().BeNull();
    }

    [Fact]
    public async Task ReadAsync_NoZoneGiven_IsAnError_NeverTheServersOwnZone()
    {
        // Arrange
        var file = new ExportFile("Alex.txt", TimeZone: null);

        // Act
        var reading = () => WhatsAppExportReader.ReadAsync(
            ZipArchives.Upload(Utf8(MessageOf(WhatsAppSource.Android, "hi"))), file, new RecordingCorpusSink(),
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        await reading.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task ReadAsync_MessagesDeletedForEveryone_StayAsWhoDeletedThemAndWhen_NoOnesMessages()
    {
        // Arrange
        var text = Lines(
            "[11/19/26, 8:21:47 PM] Alex: hi",
            "[11/19/26, 8:21:48 PM] You: You deleted this message",
            "[11/19/26, 8:21:49 PM] Alex: This message was deleted",
            "[11/19/26, 8:21:50 PM] You: ok");
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await ReadAsync(WebArchive(text, "# WhatsApp Chat Export: Alex\n"), "Alex.zip", sink);

        // Assert
        var corpus = sink.Started.Single().Messages;
        corpus.Select(message => message.ServiceEvent?.ActorUserId).Should().Equal(null, WhatsAppAccount.WebOwnerId, corpus[0].FromId, null);
        corpus.Where(message => message.ServiceEvent is not null).Should().OnlyContain(message =>
            message.FromId.Length == 0 && message.ServiceEvent!.Kind == DtoServiceEventKind.MessageUnsent);
        corpus[2].Date.Should().Be(new DateTime(2026, 11, 19, 18, 21, 49, DateTimeKind.Utc));
        corpus.Select(message => message.MessageId).Should().BeInAscendingOrder(StringComparer.Ordinal);
        sink.Completed.Single().MessagesByParticipant.Values.Sum().Should().Be(2, "a trace is no one's message");
        summary.UnsentMessages.Should().Be(2);
    }

    [Fact]
    public async Task ReadAsync_OnlyLinesOfTheServiceAndDeletedMessages_TakesNoChat_AsAChatWithNothingToAnalyze()
    {
        // Arrange
        var text = Lines("19.11.26, 20:20 - Messages and calls are end-to-end encrypted.", "19.11.26, 20:21 - Alex: This message was deleted");
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await ReadAsync(Utf8(text), "Alex.txt", sink);

        // Assert
        summary.Should().BeEquivalentTo(new { IsSingleChat = true, Conversations = 0, Messages = 0L, UnsentMessages = 0 }, options => options.ExcludingMissingMembers());
        WhatsAppSummaryWording.Of(summary).Skipped.Should().Contain(skip => skip.AsOnlyChat != null && skip.Singular == "chat with no messages");
        sink.Started.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadAsync_GroupOfMoreAuthorsThanTheAppAnalyzes_TakesNoChat_AndSkipsTheGroup()
    {
        // Arrange
        var lines = Enumerable.Range(1, ProviderLimits.MaxGroupMembers + 1).Select(number => $"19.11.26, 20:21 - Member {number}: hi").ToArray();
        var sink = new RecordingCorpusSink();

        // Act
        var summary = await ReadAsync(Utf8(Lines(lines)), "Big group.txt", sink);

        // Assert
        summary.Should().BeEquivalentTo(new { Conversations = 0, SkippedLargeGroups = 1, EmptyChats = 0 }, options => options.ExcludingMissingMembers());
        WhatsAppSummaryWording.Of(summary).Skipped.Should().ContainSingle().Which.AsOnlyChat.Should().Contain("more than 100 members");
        sink.Started.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadAsync_WhileTheFileIsParsed_ReportsOnlyItsBytes_ThenTheChatByNameAsItIsWritten()
    {
        // Arrange
        var bytes = Utf8(Lines("19.11.26, 20:21 - Alex: hi", "19.11.26, 20:22 - Ostap: hello"));
        var reports = new List<ExportReadProgress>();

        // Act
        await ReadAsync(bytes, "WhatsApp Chat with Alex.txt", new RecordingCorpusSink(), progress: new SynchronousProgress<ExportReadProgress>(reports.Add));

        // Assert
        reports.TakeWhile(report => report.Conversations == 0).Should().NotBeEmpty()
            .And.OnlyContain(report => report.Messages == 0 && report.CurrentChatName == null);
        reports.SkipWhile(report => report.Conversations == 0).Should().NotBeEmpty()
            .And.OnlyContain(report => report.Conversations == 1 && report.CurrentChatName == "Alex");
        reports[^1].Should().Be(new ExportReadProgress(bytes.Length, 1, 2, "Alex"));
    }

    [Theory]
    [InlineData(WhatsAppMedia.None, DtoMediaType.None)]
    [InlineData(WhatsAppMedia.Voice, DtoMediaType.VoiceMsg)]
    [InlineData(WhatsAppMedia.VideoMessage, DtoMediaType.Video)]
    [InlineData(WhatsAppMedia.Location, DtoMediaType.Geo)]
    [InlineData(WhatsAppMedia.Other, DtoMediaType.Other)]
    public void TypeOf_MapsEachKindOfMedia_TheVideoMessageAsAVideo(WhatsAppMedia media, DtoMediaType expected)
    {
        // Act
        var type = WhatsAppMessages.TypeOf(media);

        // Assert
        type.Should().Be(expected);
    }

    private static Task<ExportSummary> ReadAsync(
        byte[] file, string uploadedName, RecordingCorpusSink sink, DtoUser? sessionOwner = null, IProgress<ExportReadProgress>? progress = null) =>
        WhatsAppExportReader.ReadAsync(
            ZipArchives.Upload(file), new ExportFile(uploadedName, TestTimeZones.Kyiv, KnownOwner: sessionOwner), sink, progress, TestContext.Current.CancellationToken);
}
