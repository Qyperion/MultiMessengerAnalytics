using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Exceptions;
using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.FileImport.Json;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Text.Json;
using System.Text.Json.Nodes;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.Signal.SignalExport;
using static MultiMessengerAnalytics.UnitTests.TestSupport.FileImports;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Signal;

public class SignalExportReaderChatsTests
{
    private const ulong OwnChat = 4;

    private static readonly string TeamId = ExportIds.Of("Team");

    private static async Task<(ExportSummary Summary, RecordingCorpusSink Sink)> ReadAsync(SignalExport export)
    {
        var sink = new RecordingCorpusSink();
        return (await export.ReadAsync(sink), sink);
    }

    private static List<DtoMessage> MessagesOf(RecordingCorpusSink sink, string conversationId) =>
        sink.Started.Single(chat => chat.Id == conversationId).Messages;

    [Fact]
    public async Task ReadAsync_EveryKindOfChat_IdsFromAccountIdsAndNames()
    {
        // Arrange
        var export = WithChats()
            .Chat(OwnChat, SelfRecipient)
            .Text(AlexChat, AlexRecipient, FirstSentMs, "hi")
            .Text(GroupChat, DariaRecipient, FirstSentMs + 1000, "hello all")
            .Text(DariaChat, SelfRecipient, FirstSentMs + 2000, "hey")
            .Text(OwnChat, SelfRecipient, FirstSentMs + 3000, "a note to myself");

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert
        summary.Should().BeEquivalentTo(new ExportSummary
        {
            Owner = new DtoUser { Id = OwnerId, FirstName = OwnerFirstName, LastName = OwnerLastName, UserName = "ostap.01" },
            PrivateChats = 2,
            HasSavedMessages = true,
            Groups = 1,
            Messages = 4,
            LatestMessageDate = At(FirstSentMs + 3000),
        });
        sink.Started.Select(chat => (chat.Kind, chat.Id)).Should().Equal(
            (ConversationKind.Private, AlexId), (ConversationKind.Group, TeamId), (ConversationKind.Private, DariaId), (ConversationKind.Private, OwnerId));
        sink.Completed.Select(chat => (chat.Kind, chat.Id)).Should().Equal(
            new[] { (ConversationKind.Private, AlexId), (ConversationKind.Private, DariaId), (ConversationKind.Private, OwnerId), (ConversationKind.Group, TeamId) }
                .OrderBy(chat => chat.Item1).ThenBy(chat => chat.Item2, StringComparer.Ordinal));
        var alex = sink.Completed.Single(chat => chat.Id == AlexId);
        alex.Dialog!.Recipient.Should().BeEquivalentTo(new { FirstName = "Alex", LastName = "Brook", UserName = string.Empty });
        alex.Dialog.Recipient!.Id.Id.Should().Be(AlexId);
        alex.Participants.Select(user => user.Id.Id).Should().Equal(AlexId, OwnerId);
        sink.Completed.Single(chat => chat.Id == OwnerId).Dialog!.Recipient!.Id.Id.Should().Be(OwnerId);
        sink.Completed.Single(chat => chat.Id == TeamId).Chat.Should().BeEquivalentTo(new { Title = "Team", MembersCount = 3, MessagesCount = 1 });
        MessagesOf(sink, AlexId).Single().Should().BeEquivalentTo(new { MessageId = IdAt(FirstSentMs), FromId = AlexId, Date = At(FirstSentMs), Text = "hi" });
        MessagesOf(sink, DariaId).Single().FromId.Should().Be(OwnerId);
    }

    [Fact]
    public async Task ReadAsync_MessagesOfChatsInterleave_EachChatTakesItsOwnInOrder()
    {
        // Arrange
        var export = WithChats()
            .Text(AlexChat, AlexRecipient, FirstSentMs, "a1")
            .Text(DariaChat, DariaRecipient, FirstSentMs + 1, "d1")
            .Text(AlexChat, SelfRecipient, FirstSentMs + 2, "a2")
            .Text(DariaChat, SelfRecipient, FirstSentMs + 3, "d2")
            .Text(AlexChat, AlexRecipient, FirstSentMs + 4, "a3");

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert
        summary.Messages.Should().Be(5);
        MessagesOf(sink, AlexId).Select(message => message.Text).Should().Equal("a1", "a2", "a3");
        MessagesOf(sink, DariaId).Select(message => message.Text).Should().Equal("d1", "d2");
        sink.Completed.Single(chat => chat.Id == AlexId).MessagesByParticipant.Should().BeEquivalentTo(new Dictionary<string, int> { [AlexId] = 2, [OwnerId] = 1 });
    }

    [Fact]
    public async Task ReadAsync_MessagesOfTheSameMillisecond_TakeTheNextIds()
    {
        // Arrange
        var export = WithChats()
            .Text(AlexChat, AlexRecipient, FirstSentMs, "one")
            .Text(AlexChat, SelfRecipient, FirstSentMs, "two")
            .Text(AlexChat, AlexRecipient, FirstSentMs + 1, "three");

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert
        MessagesOf(sink, AlexId).Select(message => message.MessageId).Should().Equal(IdAt(FirstSentMs), IdAt(FirstSentMs, 1), IdAt(FirstSentMs + 1));
    }

    [Fact]
    public async Task ReadAsync_MessageThatCameLate_TakesTheIdAfterTheChatsLast_KeepingItsTime()
    {
        // Arrange — stored after a later one, as a message delivered late is.
        var export = WithChats()
            .Text(AlexChat, AlexRecipient, FirstSentMs + 5000, "later")
            .Text(AlexChat, SelfRecipient, FirstSentMs, "sent first, stored second")
            .Text(AlexChat, AlexRecipient, FirstSentMs + 6000, "after");

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert
        MessagesOf(sink, AlexId).Select(message => (message.MessageId, message.Date)).Should().Equal(
            (IdAt(FirstSentMs + 5000), At(FirstSentMs + 5000)),
            (IdAt(FirstSentMs + 5000, 1), At(FirstSentMs)),
            (IdAt(FirstSentMs + 6000), At(FirstSentMs + 6000)));
        sink.Completed.Single(chat => chat.Id == AlexId).Dialog.Should().BeEquivalentTo(new
        {
            LastMessageId = IdAt(FirstSentMs + 6000),
            LastMessageDate = At(FirstSentMs + 6000),
            MessagesCount = 3,
        });
    }

    [Fact]
    public async Task ReadAsync_ChatWithNoMessageToKeep_IsNeverOpened_AndCounted()
    {
        // Arrange
        var export = WithChats()
            .Text(AlexChat, AlexRecipient, FirstSentMs, "hi")
            .Update(DariaChat, FirstSentMs, Json("""{"simpleUpdate":{"type":"IDENTITY_UPDATE"}}"""));

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert
        sink.Started.Select(chat => chat.Id).Should().Equal(AlexId);
        summary.Should().BeEquivalentTo(new { PrivateChats = 1, Groups = 0, EmptyChats = 2, ServiceLines = 1 });
    }

    [Fact]
    public async Task ReadAsync_GroupOfNothingButItsEvents_IsNeverOpened_AndCounted()
    {
        // Arrange
        var export = WithChats()
            .Text(AlexChat, AlexRecipient, FirstSentMs, "hi")
            .Update(GroupChat, FirstSentMs, DariaAdded)
            .Update(GroupChat, FirstSentMs + 1000, DariaLeft);

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert — the third chat, with Daria, holds nothing at all.
        sink.Started.Select(chat => chat.Id).Should().Equal(AlexId);
        summary.Should().BeEquivalentTo(new { PrivateChats = 1, Groups = 0, Messages = 1, EmptyChats = 2 });
    }

    [Fact]
    public async Task ReadAsync_LinesBeforeAGroupsFirstMessage_ComeInWithIt_InTheFilesOrder()
    {
        // Arrange
        var export = WithChats()
            .Update(GroupChat, FirstSentMs, DariaAdded)
            .Item(GroupChat, AlexRecipient, FirstSentMs + 1000, "remoteDeletedMessage", new JsonObject())
            .Update(GroupChat, FirstSentMs + 2000, DariaLeft)
            .Text(GroupChat, AlexRecipient, FirstSentMs + 3000, "hi")
            .Text(GroupChat, SelfRecipient, FirstSentMs + 4000, "hello");

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert
        MessagesOf(sink, TeamId).Select(message => (message.MessageId, Kind: message.ServiceAction?.Type.ToString() ?? message.ServiceEvent?.Kind.ToString() ?? message.Text))
            .Should().Equal(
                (IdAt(FirstSentMs), "Joined"),
                (IdAt(FirstSentMs + 1000), "MessageUnsent"),
                (IdAt(FirstSentMs + 2000), "Left"),
                (IdAt(FirstSentMs + 3000), "hi"),
                (IdAt(FirstSentMs + 4000), "hello"));
        summary.Should().BeEquivalentTo(new { Groups = 1, Messages = 5, UnsentMessages = 1 });
    }

    private static JsonObject DariaAdded =>
        Json($$$"""{"groupChange":{"updates":[{"groupMemberAddedUpdate":{"updaterAci":"{{{AlexAci}}}","newMemberAci":"{{{DariaAci}}}"}}]}}""");

    private static JsonObject DariaLeft => Json($$$"""{"groupChange":{"updates":[{"groupMemberLeftUpdate":{"aci":"{{{DariaAci}}}"}}]}}""");

    [Fact]
    public async Task ReadAsync_ChatsOfKindsLeftOut_AreCountedByKind_TheirMessagesDropped()
    {
        // Arrange
        (string Aci, string Role)[] crowd = [.. Enumerable.Range(100, ProviderLimits.MaxGroupMembers + 1).Select(seed => (AciOf((byte)seed), "DEFAULT"))];
        var export = WithChats()
            .Line("""{"recipient":{"id":"2","releaseNotes":{}}}""")
            .Line("""{"recipient":{"id":"3","distributionList":{"distributionId":"AAAAAAAAAAAAAAAAAAAAAA==","distributionList":{"name":"My Story"}}}}""")
            .Line("""{"recipient":{"id":"4","callLink":{"name":"Weekly call"}}}""")
            .Line("""{"recipient":{"id":"5","futureRecipient":{}}}""")
            .Group(81, "Crowd", crowd)
            .Chat(10, 2)
            .Chat(11, 81)
            .Chat(12, 5)
            .Chat(13, 999)
            .Text(AlexChat, AlexRecipient, FirstSentMs, "kept")
            .Text(10, 2, FirstSentMs, "news")
            .Text(11, AlexRecipient, FirstSentMs, "crowd")
            .Text(12, AlexRecipient, FirstSentMs, "future")
            .Text(55, AlexRecipient, FirstSentMs, "of no chat");

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert
        sink.Started.Select(chat => chat.Id).Should().Equal(AlexId);
        summary.Should().BeEquivalentTo(new
        {
            SkippedServiceChats = 1,
            SkippedLargeGroups = 1,
            SkippedUnknownChats = 2,
            UnknownChatTypes = new[] { "futureRecipient" },
            Messages = 1L,
        });
    }

    [Fact]
    public async Task ReadAsync_GroupsOfTheSameName_StayApart_EachAfterTheFirstByItsPlace()
    {
        // Arrange
        var export = WithChats()
            .Group(81, "Team", (OwnerAci, "DEFAULT"), (AlexAci, "DEFAULT"))
            .Chat(5, 81)
            .Text(GroupChat, AlexRecipient, FirstSentMs, "first team")
            .Text(5, AlexRecipient, FirstSentMs, "second team");

        // Act
        var (_, sink) = await ReadAsync(export);

        // Assert
        sink.Started.Select(chat => chat.Id).Should().Equal(TeamId, ExportIds.Of("Team\n2"));
        sink.Completed.Select(chat => chat.Chat!.Title).Should().OnlyContain(title => title == "Team");
    }

    [Fact]
    public async Task ReadAsync_GroupRoster_ListsEveryMemberWithTheirRank_ThenThoseWhoWroteAndLeft()
    {
        // Arrange — Daria wrote but is no longer in the group.
        var export = new SignalExport()
            .Account()
            .Self()
            .Contact(AlexRecipient, AlexAci, "Alex")
            .Contact(DariaRecipient, DariaAci, "Daria")
            .Group(GroupRecipient, "Team", (OwnerAci, "ADMINISTRATOR"), (AlexAci, "DEFAULT"), (AlexAci, "DEFAULT"))
            .Chat(GroupChat, GroupRecipient)
            .Text(GroupChat, DariaRecipient, FirstSentMs, "bye");

        // Act
        var (_, sink) = await ReadAsync(export);

        // Assert
        var roster = sink.Completed.Single().Roster!;
        roster.Users.Select(user => (user.Id.Id, user.FullName)).Should().Equal((OwnerId, Owner), (AlexId, "Alex"), (DariaId, "Daria"));
        roster.Participants.Select(place => (place.UserId, place.Rank, place.JoinedDate)).Should().Equal(
            (OwnerId, DtoChatParticipantRank.Admin, null),
            (AlexId, DtoChatParticipantRank.Member, null));
        sink.Completed.Single().Participants.Select(user => user.Id.Id).Should().Equal(DariaId);
    }

    [Fact]
    public async Task ReadAsync_ContactNames_AsSignalShowsThem_IdsFromTheStrongestKey()
    {
        // Arrange
        var pni = AciOf(77);
        var export = new SignalExport()
            .Account()
            .Self()
            .Contact(20, AciOf(20), "Profile", "Name", """ "nickname":{"given":"Kum"},"systemGivenName":"System","systemFamilyName":"Name" """)
            .Contact(21, AciOf(21), "Profile", "Name", """ "systemGivenName":"Book","systemFamilyName":"Entry" """)
            .Contact(22, null, "Profile", "Only", $$""" "pni":"{{pni}}" """)
            .Contact(23, null, string.Empty, more: """ "e164":"380500000001","username":"kvitka.7" """)
            .Contact(24, null, string.Empty, more: """ "e164":380500000002 """)
            .Contact(25, null, string.Empty, more: """ "username":"lonely.9" """);
        foreach (ulong recipient in new ulong[] { 20, 21, 22, 23, 24, 25 })
            export.Chat(recipient, recipient).Text(recipient, recipient, FirstSentMs, "hi");

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert
        sink.Completed.Select(chat => chat.Dialog!.Recipient!).Select(user => (user.Id.Id, user.FullName, user.UserName, user.Phone)).Should().BeEquivalentTo(new[]
        {
            (IdOfAci(AciOf(20)), "Kum", string.Empty, string.Empty),
            (IdOfAci(AciOf(21)), "Book Entry", string.Empty, string.Empty),
            (IdOfAci(pni), "Profile Only", string.Empty, string.Empty),
            (ExportIds.Of("e164:380500000001"), "+380500000001", "kvitka.7", "380500000001"),
            (ExportIds.Of("e164:380500000002"), "+380500000002", string.Empty, "380500000002"),
            (ExportIds.Of("username:lonely.9"), "lonely.9", "lonely.9", string.Empty),
        });
    }

    [Theory]
    [InlineData(""" "nickname":{"given":"Kum"},"systemGivenName":"Book" """, "Kum")]
    [InlineData(""" "systemGivenName":"Book","systemFamilyName":"Entry","systemNickname":"Booky" """, "Book Entry")]
    [InlineData(""" "systemNickname":"Booky","profileGivenName":"Self" """, "Booky")]
    [InlineData(""" "profileGivenName":"Self","profileFamilyName":"Named","sharedName":{"given":"Card"} """, "Self Named")]
    [InlineData(""" "sharedName":{"given":"Card","family":"Holder"},"e164":"380500000001" """, "Card Holder")]
    [InlineData(""" "e164":"380500000001","username":"kvitka.7" """, "+380500000001")]
    [InlineData(""" "username":"kvitka.7" """, "kvitka.7")]
    public async Task ReadAsync_ContactName_EachSourceBeforeTheNext_AsSignalsPhoneAppsOrderThem(string fields, string name)
    {
        // Arrange
        var export = new SignalExport()
            .Account()
            .Self()
            .Contact(20, AciOf(20), string.Empty, more: fields)
            .Chat(20, 20)
            .Text(20, 20, FirstSentMs, "hi");

        // Act
        var (_, sink) = await ReadAsync(export);

        // Assert
        var partner = sink.Completed.Single().Dialog!.Recipient!;
        (partner.Id.Id, partner.FullName).Should().Be((IdOfAci(AciOf(20)), name));
    }

    [Fact]
    public async Task ReadAsync_TheOnlyAccountIdAGroupListsThatNoContactCarries_IsTheAccountsOwn()
    {
        // Arrange
        var export = WithChats()
            .Item(GroupChat, AlexRecipient, FirstSentMs, "standardMessage", new JsonObject
            {
                ["text"] = Body("\uFFFC look", Json($$"""{"length":1,"mentionAci":"{{OwnerAci}}"}""")),
            });

        // Act
        var (_, sink) = await ReadAsync(export);

        // Assert
        var message = MessagesOf(sink, TeamId).Single();
        message.Text.Should().Be($"@{Owner} look");
        message.Entities!.Single().UserId.Should().Be(OwnerId);
    }

    [Fact]
    public async Task ReadAsync_SeveralAccountIdsNoContactCarries_NoneIsTakenForTheAccounts()
    {
        // Arrange
        var stranger = AciOf(42);
        var export = WithChats()
            .Group(81, "Others", (stranger, "DEFAULT"), (AlexAci, "DEFAULT"))
            .Text(GroupChat, AlexRecipient, FirstSentMs, "hi")
            .Update(GroupChat, FirstSentMs + 1000, Json($$$"""{"groupChange":{"updates":[{"groupMemberLeftUpdate":{"aci":"{{{OwnerAci}}}"}}]}}"""));

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert — the account's place in the group goes to a person without a name.
        MessagesOf(sink, TeamId).Single().Text.Should().Be("hi");
        summary.ServiceLines.Should().Be(1);
        sink.Completed.Single().Roster!.Users.Select(user => (user.Id.Id, user.FullName)).Should().Equal(
            (IdOfAci(OwnerAci), string.Empty), (AlexId, "Alex Brook"), (DariaId, "Daria Stone"));
    }

    [Fact]
    public async Task ReadAsync_NoAccountIdNoContactCarries_WhatHappenedToAnUnknownOneIsALineOfTheService()
    {
        // Arrange — the account is in no group of the file.
        var stranger = AciOf(42);
        var export = new SignalExport()
            .Account()
            .Self()
            .Contact(AlexRecipient, AlexAci, "Alex")
            .Group(GroupRecipient, "Team", (AlexAci, "DEFAULT"))
            .Chat(GroupChat, GroupRecipient)
            .Update(GroupChat, FirstSentMs, Json($$$"""{"groupChange":{"updates":[{"groupMemberAddedUpdate":{"updaterAci":"{{{AlexAci}}}","newMemberAci":"{{{stranger}}}"}}]}}"""))
            .Text(GroupChat, AlexRecipient, FirstSentMs + 1000, "hi")
            .Update(GroupChat, FirstSentMs + 2000, Json($$$"""{"groupChange":{"updates":[{"groupMemberRemovedUpdate":{"removerAci":"{{{AlexAci}}}","removedAci":"{{{stranger}}}"}}]}}"""));

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert
        MessagesOf(sink, TeamId).Single().Text.Should().Be("hi");
        summary.ServiceLines.Should().Be(2);
    }

    [Fact]
    public async Task ReadAsync_LineOfSeveralChanges_ReadsAsWhatHappenedToThoseItsFileKnows()
    {
        // Arrange — Alex adds someone unknown and Daria, then removes the unknown one as Daria leaves.
        var stranger = AciOf(42);
        var export = new SignalExport()
            .Account()
            .Self()
            .Contact(AlexRecipient, AlexAci, "Alex")
            .Contact(DariaRecipient, DariaAci, "Daria")
            .Group(GroupRecipient, "Team", (AlexAci, "DEFAULT"))
            .Chat(GroupChat, GroupRecipient)
            .Update(GroupChat, FirstSentMs, Json($$$"""{"groupChange":{"updates":[{"groupMemberAddedUpdate":{"updaterAci":"{{{AlexAci}}}","newMemberAci":"{{{stranger}}}"}},{"groupMemberAddedUpdate":{"updaterAci":"{{{AlexAci}}}","newMemberAci":"{{{DariaAci}}}"}}]}}"""))
            .Text(GroupChat, DariaRecipient, FirstSentMs + 1000, "hi")
            .Update(GroupChat, FirstSentMs + 2000, Json($$$"""{"groupChange":{"updates":[{"groupMemberRemovedUpdate":{"removerAci":"{{{AlexAci}}}","removedAci":"{{{stranger}}}"}},{"groupMemberLeftUpdate":{"aci":"{{{DariaAci}}}"}}]}}"""));
        var names = new Dictionary<string, string> { [AlexId] = "Alex", [DariaId] = "Daria" };

        // Act
        var (_, sink) = await ReadAsync(export);

        // Assert
        MessagesOf(sink, TeamId).Select(message => message.ServiceAction).OfType<DtoServiceAction>()
            .Select(action => MembershipEventText.Describe(action.ToDomain(), names))
            .Should().Equal("Daria joined — added by Alex", "Daria left");
    }

    [Fact]
    public async Task ReadAsync_NumbersWrittenAsJsonNumbers_AreReadAsWell()
    {
        // Arrange
        var export = new SignalExport("""{"version":1,"backupTimeMs":1715636551000}""")
            .Account()
            .Line("""{"recipient":{"id":1,"self":{}}}""")
            .Record("recipient", new JsonObject { ["id"] = 10, ["contact"] = new JsonObject { ["aci"] = AlexAci, ["profileGivenName"] = "Alex" } })
            .Line("""{"chat":{"id":1,"recipientId":10}}""")
            .Record("chatItem", new JsonObject
            {
                ["chatId"] = 1,
                ["authorId"] = 10,
                ["dateSent"] = FirstSentMs,
                ["incoming"] = new JsonObject(),
                ["standardMessage"] = StandardText("hi"),
            });

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert
        summary.Messages.Should().Be(1);
        MessagesOf(sink, AlexId).Single().Should().BeEquivalentTo(new { FromId = AlexId, Date = At(FirstSentMs) });
    }

    [Fact]
    public async Task ReadAsync_WhatTheReaderDoesNotKnow_IsCountedAndReadPast()
    {
        // Arrange
        var export = WithChats()
            .Line("""{"futureFrame":{"x":1}}""")
            .Line("""{"installedStickerPack":{"packId":"AAAA"}}""")
            .Line("""{"stickerPack":{"packId":"AAAA"}}""")
            .Text(AlexChat, AlexRecipient, FirstSentMs, "hi", new JsonObject { ["futureField"] = "1" })
            .Item(AlexChat, AlexRecipient, FirstSentMs + 1, "futureMessage", new JsonObject { ["x"] = 1 })
            .Item(AlexChat, AlexRecipient, FirstSentMs + 2, "standardMessage", new JsonObject { ["text"] = Body("there"), ["futureContent"] = 1 })
            .Record("chatItem", new JsonObject { ["chatId"] = "1", ["authorId"] = "10", ["dateSent"] = Number(FirstSentMs + 3) });

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert
        MessagesOf(sink, AlexId).Select(message => message.Text).Should().Equal("hi", "there");
        summary.Should().BeEquivalentTo(new
        {
            UnknownFrames = new[] { "futureFrame" },
            UnknownMessageTypes = new[] { "futureMessage" },
            UnknownKeys = new[] { "chatItem.futureField", "standardMessage.futureContent" },
        });
    }

    [Fact]
    public async Task ReadAsync_EnumValueAnOlderExporterWroteAsItsNumber_IsAValueUnknown_NotOneLeftOut()
    {
        // Arrange
        var export = new SignalExport()
            .Account()
            .Self()
            .Contact(AlexRecipient, AlexAci, "Alex", "Brook")
            .Record("recipient", Json($$$"""
                {"id":"{{{GroupRecipient}}}","group":{"snapshot":{"title":{"title":"Team"},"members":[
                {"userId":"{{{OwnerAci}}}","role":5},{"userId":"{{{AlexAci}}}","role":"DEFAULT"}]}} }
                """))
            .Chat(AlexChat, AlexRecipient)
            .Chat(GroupChat, GroupRecipient)
            .Update(AlexChat, FirstSentMs, Json("""{"individualCall":{"type":"AUDIO_CALL","direction":3,"state":7}}"""))
            .Update(GroupChat, FirstSentMs + 1, Json($$$"""{"groupCall":{"state":12,"startedCallRecipientId":"{{{AlexRecipient}}}"}}"""))
            .Item(AlexChat, AlexRecipient, FirstSentMs + 2, "standardMessage", Json("""
                {"text":{"body":"look","bodyRanges":[{"length":4,"style":9}]},
                "attachments":[{"pointer":{"contentType":"image/jpeg"},"flag":9}]}
                """));

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert
        MessagesOf(sink, AlexId).Select(message => (message.FromId, message.Call.DiscardReason, message.Media.Type)).Should().Equal(
            (AlexId, DtoCallDiscardReason.None, DtoMediaType.None),
            (AlexId, DtoCallDiscardReason.None, DtoMediaType.Photo));
        summary.UnknownValues.Should().Equal(
            "attachment.flag=9", "bodyRange.style=9", "groupCall.state=12", "individualCall.direction=3", "individualCall.state=7", "member.role=5");
    }

    [Fact]
    public async Task ReadAsync_KeysAndSecretsAnOlderExporterLeftInTheFile_ReachNeitherTheCorpusNorTheSummary()
    {
        // Arrange — libsignal before 0.107 left keys in the lines.
        var secrets = Enumerable.Range(200, 12).Select(seed => Convert.ToBase64String(Enumerable.Repeat((byte)seed, 32).ToArray())).ToArray();
        var export = new SignalExport($$$"""{"version":"1","backupTimeMs":"1715636551000","mediaRootBackupKey":"{{{secrets[0]}}}"}""")
            .Record("account", Json($$$"""{"givenName":"{{{OwnerFirstName}}}","familyName":"{{{OwnerLastName}}}","profileKey":"{{{secrets[1]}}}","svrPin":"{{{secrets[2]}}}"}"""))
            .Self()
            .Contact(AlexRecipient, AlexAci, "Alex", "Brook", $$$""" "profileKey":"{{{secrets[3]}}}","identityKey":"{{{secrets[4]}}}" """)
            .Record("recipient", Json($$$"""
                {"id":"{{{GroupRecipient}}}","group":{"masterKey":"{{{secrets[5]}}}","snapshot":{"title":{"title":"Team"},
                "inviteLinkPassword":"{{{secrets[6]}}}","members":[{"userId":"{{{OwnerAci}}}"},{"userId":"{{{AlexAci}}}"}]}} }
                """))
            .Record("recipient", Json($$$"""{"id":"90","callLink":{"rootKey":"{{{secrets[7]}}}","adminKey":"{{{secrets[8]}}}"}}"""))
            .Record("stickerPack", Json($$$"""{"packId":"AAAA","packKey":"{{{secrets[9]}}}"}"""))
            .Chat(AlexChat, AlexRecipient)
            .Chat(GroupChat, GroupRecipient)
            .Item(AlexChat, AlexRecipient, FirstSentMs, "standardMessage", Json($$$"""
                {"attachments":[{"pointer":{"contentType":"image/jpeg","locatorInfo":{"key":"{{{secrets[10]}}}","localKey":"{{{secrets[11]}}}","size":4096}} }]}
                """))
            .Text(GroupChat, AlexRecipient, FirstSentMs + 1, "hi");

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert
        summary.Should().BeEquivalentTo(new
        {
            Messages = 2L,
            UnknownFrames = Array.Empty<string>(),
            UnknownKeys = Array.Empty<string>(),
            UnknownValues = Array.Empty<string>(),
        });
        var everything = JsonSerializer.Serialize(new { summary, sink.Completed, Messages = sink.Started.Select(chat => chat.Messages) });
        everything.Should().Contain(AlexId);
        secrets.Should().AllSatisfy(secret => everything.Should().NotContain(secret));
    }

    [Fact]
    public async Task ReadAsync_KeysOfNewerExporters_AreReadPast_AReplyToAMessageOfAGroupLeftUnlinked()
    {
        // Arrange
        var export = new SignalExport()
            .Account()
            .Self()
            .Contact(AlexRecipient, AlexAci, "Alex", "Brook", $$$""" "hiddenAtTimestamp":"{{{FirstSentMs}}}","profileSharing":true """)
            .Record("recipient", Json($$$"""
                {"id":"{{{GroupRecipient}}}","group":{"deletedTombstone":true,"snapshot":{"title":{"title":"Team"},
                "members":[{"userId":"{{{OwnerAci}}}"},{"userId":"{{{AlexAci}}}"}]}} }
                """))
            .Chat(AlexChat, AlexRecipient)
            .Chat(GroupChat, GroupRecipient)
            .Text(GroupChat, SelfRecipient, FirstSentMs, "plans?")
            .Item(AlexChat, AlexRecipient, FirstSentMs + 1, "standardMessage", Json($$$"""
                {"quote":{"targetSentTimestamp":"{{{FirstSentMs}}}","authorId":"{{{SelfRecipient}}}","privateReplyGroupRecipientId":"{{{GroupRecipient}}}"},
                "text":{"body":"yes"},
                "attachments":[{"pointer":{"contentType":"image/jpeg","blurHash":"LEHV6n","locatorInfo":{"size":4096,"transitTierUploadTimestamp":"0"}},"clientUuid":"AAAAAAAAAAAAAAAAAAAAAA=="}]}
                """))
            .Update(GroupChat, FirstSentMs + 2, Json($$$"""{"groupChange":{"updates":[{"groupMemberRemovedUpdate":{"removerAci":"{{{OwnerAci}}}","removedAci":"{{{AlexAci}}}","deleteData":true}}]}}"""));

        // Act
        var (summary, sink) = await ReadAsync(export);

        // Assert
        MessagesOf(sink, AlexId).Single().Should().BeEquivalentTo(new { Text = "yes", ReplyToMessageId = (string?)null });
        MessagesOf(sink, TeamId).Last().ServiceAction!.Type.Should().Be(DtoMembershipEventType.Left);
        summary.Should().BeEquivalentTo(new
        {
            PrivateChats = 1,
            Groups = 1,
            UnlinkedReplies = 1,
            UnknownFrames = Array.Empty<string>(),
            UnknownKeys = Array.Empty<string>(),
            UnknownValues = Array.Empty<string>(),
            UnknownActions = Array.Empty<string>(),
        });
    }

    [Fact]
    public async Task ReadAsync_FileThatBreaksOff_IsDamaged_NamingTheChatOfTheLastMessage()
    {
        // Arrange
        var export = WithChats()
            .Text(GroupChat, AlexRecipient, FirstSentMs, "hi")
            .Line("""{"chatItem":{"chatId":"2","authorId":""");

        // Act
        var rejection = await export.RejectionAsync(lastLineEnds: false);

        // Assert
        rejection.Should().BeEquivalentTo(new { Problem = SignalFormatProblem.Damaged, Reason = FileImportRejection.Damaged, ConversationName = "Team" });
    }

    [Fact]
    public async Task ReadAsync_LineThatIsNoJson_BetweenTwoRecords_IsDamaged_NamingTheChatOfTheLastMessage()
    {
        // Arrange
        var export = WithChats()
            .Text(GroupChat, AlexRecipient, FirstSentMs, "hi")
            .Line("""{"chatItem":{"chatId":"2","authorId":""")
            .Text(GroupChat, AlexRecipient, FirstSentMs + 1, "still here");

        // Act
        var rejection = await export.RejectionAsync();

        // Assert
        rejection.Should().BeEquivalentTo(new { Problem = SignalFormatProblem.Damaged, Reason = FileImportRejection.Damaged, ConversationName = "Team" });
    }

    [Fact]
    public async Task ReadAsync_LineTooLongToRead_IsDamaged()
    {
        // Arrange
        var export = WithChats()
            .Text(GroupChat, AlexRecipient, FirstSentMs, "hi")
            .Line(new string('x', JsonLinesReader.DefaultMaxLineBytes + 1))
            .Text(GroupChat, AlexRecipient, FirstSentMs + 1, "still here");

        // Act
        var rejection = await export.RejectionAsync();

        // Assert
        rejection.Should().BeEquivalentTo(new { Problem = SignalFormatProblem.Damaged, Reason = FileImportRejection.Damaged, ConversationName = "Team" });
    }

    [Fact]
    public async Task ReadAsync_BlankLinesBetweenRecords_ArePassedOver()
    {
        // Arrange
        var export = WithChats()
            .Text(GroupChat, AlexRecipient, FirstSentMs, "hi")
            .Line(string.Empty)
            .Line(" \r")
            .Text(GroupChat, AlexRecipient, FirstSentMs + 1, "still here")
            .Line(string.Empty);

        // Act
        var (_, sink) = await ReadAsync(export);

        // Assert
        MessagesOf(sink, TeamId).Select(message => message.Text).Should().Equal("hi", "still here");
    }

    [Theory]
    [InlineData("PK\u0003\u0004 not a text file at all", SignalFormatProblem.NotJsonLines, FileImportRejection.WrongFileType)]
    [InlineData("""{"version":1}""", SignalFormatProblem.NotSignalExport, FileImportRejection.UnknownContent)]
    [InlineData("""{"account":{"givenName":"Ostap"}}""", SignalFormatProblem.NotSignalExport, FileImportRejection.UnknownContent)]
    [InlineData("[1,2,3]", SignalFormatProblem.NotSignalExport, FileImportRejection.UnknownContent)]
    public async Task ReadAsync_FileThatIsNoSignalExport_IsTurnedDown(string firstLine, SignalFormatProblem problem, FileImportRejection reason)
    {
        // Arrange
        var export = new SignalExport(firstLine).Account();

        // Act
        var rejection = await export.RejectionAsync();

        // Assert
        rejection.Should().BeEquivalentTo(new { Problem = problem, Reason = reason });
    }

    [Fact]
    public async Task ReadAsync_EmptyFile_IsNoSignalExport()
    {
        // Act
        var rejection = await new SignalExport(header: null).RejectionAsync();

        // Assert
        rejection.Problem.Should().Be(SignalFormatProblem.NotSignalExport);
    }

    [Fact]
    public async Task ReadAsync_NoChatToTake_TakesNoChat_AndTellsWhatTheFileHeld()
    {
        // Arrange
        var export = new SignalExport()
            .Account()
            .Self()
            .Line("""{"recipient":{"id":"2","releaseNotes":{}}}""")
            .Chat(1, 2)
            .Text(1, 2, FirstSentMs, "news");

        // Act
        var (summary, _) = await ReadAsync(export);

        // Assert
        summary.Conversations.Should().Be(0);
        SignalSummaryWording.Of(summary).Skipped.Single().Should().BeEquivalentTo(new { Count = 1, Singular = "Signal's own release notes chat" });
    }

    [Fact]
    public async Task ReadAsync_ReportsProgress_TheChatsOpenedAndTheMessages()
    {
        // Arrange
        var reports = new List<ExportReadProgress>();
        var export = WithChats()
            .Text(AlexChat, AlexRecipient, FirstSentMs, "hi")
            .Text(GroupChat, AlexRecipient, FirstSentMs, "all");

        // Act
        await export.ReadAsync(new RecordingCorpusSink(), new SynchronousProgress<ExportReadProgress>(reports.Add));

        // Assert
        reports.Select(report => report.CurrentChatName).Should().Contain(["Alex Brook", "Team"]);
        reports[^1].Should().BeEquivalentTo(new { Conversations = 2, Messages = 2L, CurrentChatName = (string?)null });
        reports[^1].BytesRead.Should().Be(export.Build().Length);
    }
}
