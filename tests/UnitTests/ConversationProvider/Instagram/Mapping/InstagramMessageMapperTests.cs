using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.MetaExport.Mapping;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.Instagram.InstagramJson;
using static MultiMessengerAnalytics.UnitTests.TestSupport.MockData.MetaJson;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Instagram.Mapping;

public class InstagramMessageMapperTests
{
    private static readonly string OwnerId = MetaPeople.IdOf(Owner);

    [Theory]
    [InlineData("Liked a message")]
    [InlineData("Reacted 😂 to your message ")]
    [InlineData("Reacted 😂 to your message")]
    [InlineData("pat.partner reacted 😂 to your message ")]
    public async Task Map_NoticeOfAReaction_IsNoMessage_TheReactionStaysOnTheMessage(string notice)
    {
        // Act
        var (messages, summary) = await ReadChatAsync(
            Message(Owner, At(0), "look", $"\"reactions\": [ {Reaction("😂", Partner)} ]"),
            Message(Partner, At(1), notice));

        // Assert
        messages.Should().ContainSingle().Which.Text.Should().Be("look");
        messages[0].Reactions.Should().ContainSingle().Which.ReactorUserIds.Should().Equal(PartnerChatId);
        summary.Messages.Should().Be(1);
    }

    [Fact]
    public async Task Map_NoticeLeftOut_TakesNoPlaceAmongTheMessagesOfItsMillisecond()
    {
        // Act
        var (messages, _) = await ReadChatAsync(
            Message(Partner, At(0), "Liked a message"), Message(Owner, At(0), "first"), Message(Partner, At(0), "second"));

        // Assert
        messages.Select(message => message.MessageId).Should().Equal(Number(At(0) * 1000), Number((At(0) * 1000) + 1));
    }

    [Theory]
    [InlineData("pat.partner added a participant.")]
    [InlineData("Pat Partner changed the group photo.")]
    [InlineData("Pat Partner changed the theme to Love")]
    [InlineData("You changed the theme to Love")]
    [InlineData("Pat Partner created the group.")]
    [InlineData("A contact created the group.")]
    [InlineData("You voted for Saturday")]
    [InlineData("This poll is no longer available.")]
    [InlineData("This account can't receive your message because they don't allow new message requests from everyone.")]
    public async Task Map_LineOfWhatWasDoneInAGroup_IsNoMessage_AndLeavesThePeoplesMessagesAsTheyWere(string line)
    {
        // Act
        var (messages, summary) = await ReadGroupAsync(
            Message(Partner, At(0), "hi all"), Message(Partner, At(1), line), Message(Owner, At(2), "hi"));

        // Assert
        messages.Select(message => (message.FromId, message.Text)).Should().Equal((MetaPeople.IdOf(Partner), "hi all"), (OwnerId, "hi"));
        summary.ServiceLines.Should().Be(1);
        summary.Messages.Should().Be(2);
    }

    [Theory]
    [InlineData("Mira Member left the group.", "Mira Member", DtoMembershipEventType.Left, new[] { "Mira Member" })]
    [InlineData("A contact left the group.", "Mira Member", DtoMembershipEventType.Left, new[] { "Mira Member" })]
    [InlineData("pat.partner added Sam Sample to the group.", Partner, DtoMembershipEventType.Joined, new[] { "Sam Sample" })]
    [InlineData("pat.partner added Sam Sample and Lee Long to the group.", Partner, DtoMembershipEventType.Joined, new[] { "Sam Sample", "Lee Long" })]
    [InlineData("pat.partner added Sam Sample, Lee Long and Mira Member to the group.", Partner, DtoMembershipEventType.Joined, new[] { "Sam Sample", "Lee Long", "Mira Member" })]
    [InlineData("pat.partner added Sam Sample, Lee Long, and Mira Member to the group.", Partner, DtoMembershipEventType.Joined, new[] { "Sam Sample", "Lee Long", "Mira Member" })]
    [InlineData("A contact added Lee Long and 2 others to the group.", Partner, DtoMembershipEventType.Joined, new[] { "Lee Long" })]
    [InlineData("Pat Partner added you to the group.", Partner, DtoMembershipEventType.Joined, new[] { Owner })]
    [InlineData("A contact added you and 3 others to the group.", Partner, DtoMembershipEventType.Joined, new[] { Owner })]
    [InlineData("pat.partner removed Sam Sample from the group.", Partner, DtoMembershipEventType.Left, new[] { "Sam Sample" })]
    [InlineData("A contact removed Sam Sample from the group.", Partner, DtoMembershipEventType.Left, new[] { "Sam Sample" })]
    public async Task Map_LineOfWhoCameOrWentInAGroup_IsTheGroupsEvent_UnderNoOne(string line, string sender, DtoMembershipEventType type, string[] members)
    {
        // Act
        var (messages, summary) = await ReadGroupAsync(
            Message(Owner, At(0), "You sent an attachment."), Message(Partner, At(1), "hi all"), Message(sender, At(2), line), Message(Owner, At(3), "hi"));

        // Assert
        messages.Should().HaveCount(4);
        var action = messages[2].ServiceAction!;
        messages[2].FromId.Should().BeEmpty();
        messages[2].Text.Should().BeEmpty();
        action.Type.Should().Be(type);
        action.AffectedUserIds.Should().Equal(members.Select(MetaPeople.IdOf));
        action.ActorUserId.Should().Be(MetaPeople.IdOf(sender));
        summary.ServiceLines.Should().Be(0);
    }

    [Theory]
    [InlineData("Pat Partner named the group Weekend plans.", Partner)]
    [InlineData("You named the group Weekend plans.", Owner)]
    [InlineData("A contact named the group Weekend plans.", "Mira Member")]
    public async Task Map_LineOfAGroupsNewName_IsItsRename(string line, string sender)
    {
        // Act
        var (messages, _) = await ReadGroupAsync(Message(sender, At(0), line), Message(Partner, At(1), "hi"));

        // Assert
        messages[0].ServiceAction.Should().BeEquivalentTo(new DtoServiceAction
        {
            Type = DtoMembershipEventType.TitleChanged,
            ActorUserId = MetaPeople.IdOf(sender),
            NewTitle = "Weekend plans",
            AffectedUserIds = [],
        });
    }

    [Fact]
    public async Task Map_GroupsEventNamingTheOwner_WhomNothingTellsYet_NamesTheOwnersStandIn_AMemberButNoAuthor()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new InstagramArchive().Chat(GroupFolder, Group("Team", [Owner, Partner, "Mira Member"],
            Message(Partner, At(1), "hi"),
            Message(Partner, At(0), "Pat Partner added you to the group.")));

        // Act
        var summary = await archive.ReadAsync(sink);

        // Assert
        sink.Started.Single().Messages[0].ServiceAction.Should().BeEquivalentTo(new
        {
            Type = DtoMembershipEventType.Joined,
            AffectedUserIds = new[] { ExportOwnerPlaceholder.UserId },
            ActorUserId = MetaPeople.IdOf(Partner),
        });
        summary.ServiceLines.Should().Be(0);
        var conversation = sink.Completed.Single();
        conversation.Participants.Select(user => user.Id.Id).Should().Contain(ExportOwnerPlaceholder.UserId);
        conversation.MessagesByParticipant.Keys.Should().NotContain(ExportOwnerPlaceholder.UserId);
    }

    [Fact]
    public async Task Map_GroupsEventNamingTheOwner_NamesTheStandIn_WhateverTheProfileAndTheChatsBeforeTold()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new InstagramArchive()
            .Owner()
            .Chat(PartnerFolder, Private(Partner, Conversation(2, Partner)))
            .Chat(GroupFolder, Group("Team", [Owner, Partner, "Mira Member"],
                Message(Partner, At(10), "hi"), Message(Partner, At(9), "Pat Partner added you to the group.")));

        // Act
        var summary = await archive.ReadAsync(sink);

        // Assert
        sink.Started[1].Messages[0].ServiceAction!.AffectedUserIds.Should().Equal(ExportOwnerPlaceholder.UserId);
        summary.Owner!.Id.Id.Should().Be(OwnerId);
    }

    [Fact]
    public async Task Map_GroupsEventNamingTheOwner_IsNotOfTheOnePersonWhoseLineAboutAnAttachmentIsLearned()
    {
        // Act
        var (messages, _) = await ReadGroupAsync(
            Message(Partner, At(0), "Pat Partner hat einen Anhang gesendet.", Share(Reel)),
            Message(Partner, At(1), "Pat Partner hat einen Anhang gesendet.", Share(Reel)),
            Message("Mira Member", At(2), "Mira Member added you to the group."));

        // Assert
        messages[2].ServiceAction!.AffectedUserIds.Should().Equal(ExportOwnerPlaceholder.UserId);
    }

    [Fact]
    public async Task Map_PeopleOnlyAGroupsEventsName_AreItsMembers_ButNoAuthors()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new InstagramArchive().Chat(GroupFolder, Group("Team", [Owner, Partner],
            Message("Lee Long", At(2), "Lee Long left the group."),
            Message(Partner, At(1), "pat.partner added Sam Sample to the group."),
            Message(Owner, At(0), "hi")));

        // Act
        var summary = await archive.ReadAsync(sink);

        // Assert
        var conversation = sink.Completed.Single();
        conversation.Participants.Select(user => user.Id.Id).Should().Equal(
            OwnerId, MetaPeople.IdOf(Partner), MetaPeople.IdOf("Sam Sample"), MetaPeople.IdOf("Lee Long"));
        conversation.MessagesByParticipant.Should().Equal(new Dictionary<string, int> { [OwnerId] = 1 });
    }

    [Theory]
    [InlineData("Mira left the group.", true)]
    [InlineData("You voted for Saturday", true)]
    [InlineData("You changed the theme to Love", false)]
    public async Task Map_LineOfAGroupsOwn_IsSomeonesWordsInAChatWithOnePerson(string line, bool staysText)
    {
        // Act
        var (messages, _) = await ReadChatAsync(Message(Partner, At(0), line), Message(Partner, At(1), "hi"));

        // Assert
        messages.Select(message => message.Text).Should().Equal(staysText ? [line, "hi"] : ["hi"]);
    }

    [Theory]
    [InlineData(Owner, "You shared a story.")]
    [InlineData(Partner, "Pat shared a story.")]
    [InlineData(Partner, "pat.partner shared a story.")]
    public async Task Map_LineOfASharedStory_IsNoText_ShareOrNot(string sender, string line)
    {
        // Act
        var (messages, summary) = await ReadChatAsync(
            Message(sender, At(0), line, Share("https://www.instagram.com/stories/poster.name/123/")), Message(sender, At(1), line));

        // Assert
        messages.Select(message => (message.Text, message.Media.Type)).Should().Equal(
            (string.Empty, DtoMediaType.SharedStory), (string.Empty, DtoMediaType.Other));
    }

    [Fact]
    public async Task Map_UkrainianLinesAboutAnAttachment_AreNoText()
    {
        // Act
        var (messages, summary) = await ReadChatAsync(
            Message(Partner, At(0), PartnersUkrainianLine, Share(Reel)),
            Message(Owner, At(1), OwnUkrainianLine),
            Message(Owner, At(2), "Ви надіслали вкладення"));

        // Assert
        messages.Select(message => (message.Text, message.Media.Type)).Should().Equal(
            (string.Empty, DtoMediaType.SharedReel), (string.Empty, DtoMediaType.Other), (string.Empty, DtoMediaType.Other));
    }

    [Fact]
    public async Task Map_LinesOfAnotherLanguage_AreLearnedFromTheSharesTheyComeWith()
    {
        // Act
        var (messages, _) = await ReadChatAsync(
            Message(Partner, At(0), "Pat hat einen Anhang gesendet.", Share(Reel)),
            Message(Partner, At(1), "Pat hat einen Anhang gesendet.", Share(Reel)),
            Message(Owner, At(2), "Du hast einen Anhang gesendet.", Share(Reel)),
            Message(Owner, At(3), "Du hast einen Anhang gesendet.", Share("https://www.instagram.com/p/XyZ/")),
            Message(Partner, At(4), "Mira hat einen Anhang gesendet.", Share(Reel)),
            Message(Partner, At(5), "Mira hat einen Anhang gesendet.", Share(Reel)),
            Message(Partner, At(6), "Zed hat einen Anhang gesendet."),
            Message(Owner, At(7), "Du hast einen Anhang gesendet"),
            Message(Partner, At(8), "Das Lied, das du mir gestern Abend nach dem langen Konzert in der Stadt geschickt hast, hat einen Anhang gesendet"));

        // Assert
        messages.Take(8).Should().AllSatisfy(message => message.Text.Should().BeEmpty());
        messages[6].Media.Type.Should().Be(DtoMediaType.Other, "a name the archive taught nothing about still ends as the others' lines do");
        messages[8].Text.Should().NotBeEmpty("no name is that long");
    }

    [Fact]
    public async Task Map_WhatOneChatTaught_HoldsForTheChatsAfterIt()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var archive = new InstagramArchive()
            .Chat(PartnerFolder, Private(Partner,
                Message(Partner, At(1), "Pat a envoyé une pièce jointe.", Share(Reel)),
                Message(Partner, At(0), "Pat a envoyé une pièce jointe.", Share(Reel))))
            .Chat("mira_7777777777777777", Private("Mira", Message("Mira", At(2), "Pat a envoyé une pièce jointe.")));

        // Act
        await archive.ReadAsync(sink);

        // Assert
        sink.Started[1].Messages.Single().Text.Should().BeEmpty();
    }

    [Fact]
    public async Task Map_TextSentMoreOftenAloneThanWithShares_StaysText()
    {
        // Act
        var (messages, _) = await ReadChatAsync(
            Message(Partner, At(0), "lol", Share(Reel)),
            Message(Partner, At(1), "lol", Share(Reel)),
            Message(Partner, At(2), "lol"),
            Message(Partner, At(3), "lol"),
            Message(Partner, At(4), "lol"));

        // Assert
        messages.Select(message => message.Text).Should().AllBe("lol");
    }

    [Theory]
    [InlineData(Reel, DtoMediaType.SharedReel)]
    [InlineData("https://www.instagram.com/tv/AbC123/", DtoMediaType.SharedReel)]
    [InlineData("https://www.instagram.com/p/AbC123/", DtoMediaType.SharedPost)]
    [InlineData("https://www.instagram.com/stories/poster.name/123/", DtoMediaType.SharedStory)]
    [InlineData("https://instagram.com/explore/tags/cats/", DtoMediaType.WebLink)]
    [InlineData("https://media.giphy.com/media/abc/giphy.gif", DtoMediaType.Gif)]
    [InlineData("https://example.org/article", DtoMediaType.WebLink)]
    [InlineData(null, DtoMediaType.Other)]
    public async Task Map_Share_TakesItsTypeFromItsLink_AndNeverItsCaption(string? link, DtoMediaType type)
    {
        // Act
        var (messages, _) = await ReadChatAsync(Message(Partner, At(0), extra: Share(link)));

        // Assert
        messages.Single().Media.Should().BeEquivalentTo(new DtoMedia { Type = type, Url = link, ContentOwner = "poster.name" });
        messages.Single().Text.Should().BeEmpty();
    }

    [Theory]
    [InlineData(Reel)]
    [InlineData("https://www.instagram.com/tv/AbC123/")]
    [InlineData("https://www.instagram.com/p/AbC123/")]
    public async Task Map_SharedReelOrPost_IsAForwardFromWhoPublishedIt_WithoutADate(string link)
    {
        // Act
        var (messages, _) = await ReadChatAsync(Message(Partner, At(0), PartnersUkrainianLine, Share(link)));

        // Assert
        messages.Single().ForwardInfo.Should().BeEquivalentTo(new DtoForwardInfo { SourceName = "poster.name" });
        messages.Single().IsForwarded.Should().BeTrue();
    }

    [Fact]
    public async Task Map_ShareTheSenderWroteOn_StaysTheirMessage()
    {
        // Act
        var (messages, _) = await ReadChatAsync(Message(Partner, At(0), "watch this one", Share(Reel)));

        // Assert
        messages.Single().Text.Should().Be("watch this one");
        messages.Single().Media.Type.Should().Be(DtoMediaType.SharedReel);
        messages.Single().IsForwarded.Should().BeFalse();
    }

    [Theory]
    [InlineData("https://www.instagram.com/stories/poster.name/123/")]
    [InlineData("https://example.org/article")]
    public async Task Map_OtherShares_AreNoForwards(string link)
    {
        // Act
        var (messages, _) = await ReadChatAsync(Message(Partner, At(0), extra: Share(link)));

        // Assert
        messages.Single().IsForwarded.Should().BeFalse();
    }

    [Fact]
    public async Task Map_SharedProfile_IsAContact()
    {
        // Act
        var (messages, _) = await ReadChatAsync(Message(Partner, At(0), extra: Share(
            "https://www.instagram.com/poster.name", """ "profile_share_username": "poster.name", "profile_share_name": "Poster" """)));

        // Assert
        messages.Single().Media.Type.Should().Be(DtoMediaType.Contact);
    }

    [Fact]
    public async Task Map_AnswerToAStory_KeepsItsText()
    {
        // Act
        var (messages, _) = await ReadChatAsync(
            Message(Partner, At(0), "так гарно!", Share("https://www.instagram.com/stories/poster.name/123/")));

        // Assert
        messages.Single().Text.Should().Be("так гарно!");
        messages.Single().Media.Type.Should().Be(DtoMediaType.SharedStory);
    }

    [Theory]
    [InlineData("photos", DtoMediaType.Photo)]
    [InlineData("videos", DtoMediaType.Video)]
    [InlineData("audio_files", DtoMediaType.VoiceMsg)]
    [InlineData("gifs", DtoMediaType.Gif)]
    public async Task Map_Files_TakeTheirTypeFromTheirKey_SeveralBeingOneMessage(string key, DtoMediaType type)
    {
        // Act
        var (messages, _) = await ReadChatAsync(Message(Owner, At(0), OwnUkrainianLine, $$"""
            "{{key}}": [ { "uri": "a" }, { "uri": "b" }, { "uri": "c" } ]
            """));

        // Assert
        messages.Should().ContainSingle().Which.Media.Type.Should().Be(type);
        messages[0].Text.Should().BeEmpty();
        messages[0].GroupedId.Should().BeEmpty("the export marks no album");
    }

    [Fact]
    public async Task Map_Sticker_IsASticker()
    {
        // Act
        var (messages, summary) = await ReadChatAsync(Message(Partner, At(0), extra: """ "sticker": { "uri": "messages/stickers_used/1.png", "ai_stickers": [] } """));

        // Assert
        messages.Single().Media.Type.Should().Be(DtoMediaType.Sticker);
        summary.UnknownKeys.Should().BeEmpty();
    }

    [Fact]
    public async Task Map_MessageTakenBackForEveryone_StaysAsWhoTookItBackAndWhen_NoOnesMessage()
    {
        // Act
        var (messages, summary) = await ReadChatAsync(
            Message(Partner, At(0), "hey"), Message(Partner, At(1), extra: "\"is_unsent\": true"), Message(Owner, At(2), "hi"));

        // Assert
        messages.Select(message => message.ServiceEvent?.ActorUserId).Should().Equal(null, messages[0].FromId, null);
        messages[1].Should().BeEquivalentTo(
            new { FromId = string.Empty, Text = string.Empty, ServiceEvent = new { Kind = DtoServiceEventKind.MessageUnsent } },
            options => options.ExcludingMissingMembers());
        messages[1].Date.Should().Be(DateTimeOffset.FromUnixTimeMilliseconds(At(1)).UtcDateTime);
        summary.UnsentMessages.Should().Be(1);
        summary.UnknownKeys.Should().BeEmpty();
    }

    [Fact]
    public async Task Map_MessageWithNothingButAuthorAndTime_IsSomethingSentTheExportDoesNotHold()
    {
        // Act
        var (messages, summary) = await ReadChatAsync(Message(Partner, At(0)));

        // Assert
        messages.Single().Media.Type.Should().Be(DtoMediaType.Other);
    }

    [Theory]
    [InlineData("Audio call ended", 125, DtoCallType.AudioCall, DtoCallDiscardReason.Hangup)]
    [InlineData("Audio call ended", 0, DtoCallType.AudioCall, DtoCallDiscardReason.Hangup)]
    [InlineData("You missed an audio call", 0, DtoCallType.AudioCall, DtoCallDiscardReason.Missed)]
    [InlineData("Video chat ended", 1260, DtoCallType.VideoCall, DtoCallDiscardReason.Hangup)]
    [InlineData("You missed a video chat", 0, DtoCallType.VideoCall, DtoCallDiscardReason.Missed)]
    [InlineData("Video chat", 0, DtoCallType.VideoCall, DtoCallDiscardReason.Missed)]
    [InlineData("Ви пропустили дзвінок", 0, DtoCallType.AudioCall, DtoCallDiscardReason.Missed)]
    public async Task Map_Call_KeepsItsKindDurationAndWhetherItWasMissed_ButNotItsLine(string line, int duration, DtoCallType type, DtoCallDiscardReason reason)
    {
        // Act
        var (messages, _) = await ReadChatAsync(Message(Partner, At(0), line, $"\"call_duration\": {Number(duration)}"));

        // Assert
        messages.Single().Call.Should().BeEquivalentTo(new DtoCall { Type = type, Duration = duration, DiscardReason = reason });
        messages.Single().Text.Should().BeEmpty();
        messages.Single().Media.Type.Should().Be(DtoMediaType.None);
    }

    [Theory]
    [InlineData("Video chat ended", 1260, DtoCallType.VideoCall, DtoCallDiscardReason.Hangup)]
    [InlineData("You missed an audio call", 0, DtoCallType.AudioCall, DtoCallDiscardReason.Missed)]
    public async Task Map_CallInAGroup_IsTheGroupsCall_WithoutTheOutcomeACallOfTwoHas(
        string line, int duration, DtoCallType typeOfTwo, DtoCallDiscardReason reasonOfTwo)
    {
        // Arrange
        var call = Message(Partner, At(0), line, $"\"call_duration\": {Number(duration)}");

        // Act
        var (ofTwo, _) = await ReadChatAsync(call);
        var (ofGroup, _) = await ReadGroupAsync(call);

        // Assert
        ofTwo.Single().Call.Should().BeEquivalentTo(new DtoCall { Type = typeOfTwo, Duration = duration, DiscardReason = reasonOfTwo });
        ofGroup.Single().Call.Should().BeEquivalentTo(new DtoCall { Type = DtoCallType.GroupCall, Duration = duration });
    }

    [Theory]
    [InlineData("You started an audio call", "Audio call ended", DtoCallType.AudioCall)]
    [InlineData("pat.partner started a video chat", "Video chat ended", DtoCallType.VideoCall)]
    public async Task Map_CallsStartAndEnd_AreOneCall_TheStartNoText(string start, string end, DtoCallType type)
    {
        // Act
        var (messages, summary) = await ReadChatAsync(
            Message(Partner, At(0), start), Message(Owner, At(20), "on my way"), Message(Partner, At(150), end, "\"call_duration\": 120"));

        // Assert
        messages.Select(message => (message.Text, message.Call.Type, message.Call.Duration, message.Call.DiscardReason)).Should().Equal(
            ("on my way", DtoCallType.None, 0, DtoCallDiscardReason.None),
            (string.Empty, type, 120, DtoCallDiscardReason.Hangup));
        summary.ServiceLines.Should().Be(1);
        summary.Messages.Should().Be(2);
    }

    [Theory]
    [InlineData(Owner, "You started a video chat", "Video chat ended", DtoCallType.VideoCall)]
    [InlineData(Partner, "pat.partner started an audio call", "Audio call ended", DtoCallType.AudioCall)]
    public async Task Map_CallThatEndedAtNoLengthRightAfterItsStart_WasNotAnswered(string caller, string start, string end, DtoCallType type)
    {
        // Act
        var (messages, _) = await ReadChatAsync(Message(caller, At(0), start), Message(caller, At(30), end, "\"call_duration\": 0"));

        // Assert
        messages.Single().Call.Should().BeEquivalentTo(new DtoCall { Type = type, Duration = 0, DiscardReason = DtoCallDiscardReason.Missed });
    }

    [Fact]
    public async Task Map_CallThatEndedAtNoLengthLongAfterAStart_IsACallOfNoLength_TheStartSomeonesWords()
    {
        // Act
        var (messages, summary) = await ReadChatAsync(
            Message(Owner, At(0), "You started a video chat"), Message(Owner, At(3600), "Video chat ended", "\"call_duration\": 0"));

        // Assert
        messages.Select(message => (message.Text, message.Call.DiscardReason)).Should().Equal(
            ("You started a video chat", DtoCallDiscardReason.None), (string.Empty, DtoCallDiscardReason.Hangup));
        summary.ServiceLines.Should().Be(0);
    }

    [Theory]
    [InlineData("You missed a video chat", DtoCallType.VideoCall)]
    [InlineData("You missed an audio call", DtoCallType.AudioCall)]
    public async Task Map_MissedCallWithoutALength_IsAMissedCall(string line, DtoCallType type)
    {
        // Act
        var (messages, summary) = await ReadChatAsync(Message(Partner, At(0), "pat.partner started a video chat"), Message(Partner, At(40), line));

        // Assert
        messages.Single().Call.Should().BeEquivalentTo(new DtoCall { Type = type, Duration = 0, DiscardReason = DtoCallDiscardReason.Missed });
        messages.Single().Text.Should().BeEmpty();
        summary.ServiceLines.Should().Be(1);
    }

    [Theory]
    [InlineData("I think we started a video chat")]
    [InlineData("You missed a video chat yesterday")]
    public async Task Map_WordsOfACallsLineWithNoCallAfterThem_StayText(string text)
    {
        // Act
        var (messages, _) = await ReadChatAsync(Message(Partner, At(0), text), Message(Owner, At(10), "ok"));

        // Assert
        messages.Select(message => message.Text).Should().Equal(text, "ok");
        messages.Should().AllSatisfy(message => message.Call.Type.Should().Be(DtoCallType.None));
    }

    [Fact]
    public async Task Map_Reactions_AreGroupedByEmoji_BothSpellingsOfAnEmojiAsOne_EachReactorKnownByName()
    {
        // Arrange
        const string heart = "❤";
        var heartWithSelector = heart + char.ConvertFromUtf32(0xFE0F);

        // Act
        var (messages, _) = await ReadChatAsync(Message(Owner, At(0), "news",
            $"\"reactions\": [ {Reaction(heart, Partner)}, {Reaction("😂", Partner)}, {Reaction(heartWithSelector, Owner)} ]"));

        // Assert
        messages.Single().Reactions.Should().BeEquivalentTo(
            new[]
            {
                new DtoReaction { Emoji = heart, Count = 2, ReactorUserIds = [PartnerChatId, OwnerId] },
                new DtoReaction { Emoji = "😂", Count = 1, ReactorUserIds = [PartnerChatId] },
            },
            options => options.WithStrictOrdering());
        messages.Single().ReactorsFetched.Should().BeTrue();
    }

    [Fact]
    public async Task Map_AuthorTheChatWithOnePersonDoesNotList_IsTheOwnerWhenSendingTheOwnersLine_ElseThePartner()
    {
        // Act
        var (messages, summary) = await ReadChatAsync(
            Message("Ostap Old Name", At(0), OwnUkrainianLine),
            Message("Ostap Old Name", At(1), "it is me"),
            Message("Pat Old Name", At(2), "and me"));

        // Assert
        messages.Select(message => message.FromId).Should().Equal(OwnerId, OwnerId, PartnerChatId);
    }

    [Theory]
    [InlineData("Ostap Old Name", "Du hast einen Anhang gesendet.", true)]
    [InlineData("Pat Old Name", "Pat Old Name hat einen Anhang gesendet.", false)]
    [InlineData("Pat Old Name", "Pat hat einen Anhang gesendet.", false)]
    [InlineData("Pat Old Name", "pat.partner hat einen Anhang gesendet.", false)]
    public async Task Map_AuthorNotListed_WhoseLineIsTheOnlyOneLearned_IsTheOwner_UnlessItNamesItsSender(string author, string line, bool isOwner)
    {
        // Act
        var (messages, _) = await ReadChatAsync(
            Message(author, At(0), line, Share(Reel)),
            Message(author, At(1), line, Share(Reel)),
            Message(author, At(2), "it is me"));

        // Assert
        messages.Select(message => message.FromId).Should().AllBe(isOwner ? OwnerId : PartnerChatId);
    }

    [Fact]
    public async Task Map_AuthorNotListed_BesideThePartnersLineThatEndsAsTheirs_IsTheOwner()
    {
        // Act
        var (messages, _) = await ReadChatAsync(
            Message("Ostap Old Name", At(0), "Du hast einen Anhang gesendet.", Share(Reel)),
            Message("Ostap Old Name", At(1), "Du hast einen Anhang gesendet.", Share(Reel)),
            Message(Partner, At(2), "Pat Partner hat einen Anhang gesendet.", Share(Reel)),
            Message(Partner, At(3), "Pat Partner hat einen Anhang gesendet.", Share(Reel)));

        // Assert
        messages.Select(message => message.FromId).Should().Equal(OwnerId, OwnerId, PartnerChatId, PartnerChatId);
    }
}
