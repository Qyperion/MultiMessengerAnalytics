using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport.Mapping;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.TelegramExport.Mapping;

public class TelegramExportMessageMapperTests
{
    private const long GroupId = 3003;
    private const long ChannelId = 4004;

    private readonly TelegramExportDiagnostics _diagnostics = new();

    private ExportMappedMessage? TryMap(string json, TelegramExportChatType chatType = TelegramExportChatType.Group, long chatId = GroupId) =>
        new TelegramExportMessageMapper(chatType, chatId.ToString(CultureInfo.InvariantCulture), _diagnostics).Map(TelegramExportJson.Parse(json));

    private ExportMappedMessage Map(string json, TelegramExportChatType chatType = TelegramExportChatType.Group, long chatId = GroupId) =>
        TryMap(json, chatType, chatId) ?? throw new InvalidOperationException("The message was dropped.");

    private DtoMessage MapMessage(string extra, TelegramExportChatType chatType = TelegramExportChatType.Group, long chatId = GroupId) =>
        Map(TelegramExportJson.Message(5, 11, "Ann Author", extra), chatType, chatId).Message;

    [Fact]
    public void Map_PlainMessage_FillsIdAuthorAndUtcDateFromTheUnixTime()
    {
        // Arrange
        using var culture = CultureScope.Use("tr-TR");

        // Act
        var mapped = Map(TelegramExportJson.Message(5, 11, "Ann Author", "\"text\": \"hi\"", unixTime: 1_700_000_000));

        // Assert
        mapped.AuthorUserId.Should().Be("11");
        mapped.AuthorName.Should().Be("Ann Author");
        mapped.Message.MessageId.Should().Be("5");
        mapped.Message.FromId.Should().Be("11");
        mapped.Message.Date.Should().Be(new DateTime(2023, 11, 14, 22, 13, 25, DateTimeKind.Utc));
        mapped.Message.Date.Kind.Should().Be(DateTimeKind.Utc);
        mapped.Message.Text.Should().Be("hi");
        mapped.Message.Media.Should().Be(new DtoMedia());
        mapped.Message.Call.Should().Be(new DtoCall());
        mapped.Message.ReactorsFetched.Should().BeTrue();
        mapped.Message.IsPost.Should().BeFalse();
        mapped.Message.EditDate.Should().BeNull();
        mapped.Message.ForwardInfo.Should().BeNull();
        mapped.Message.ReplyToMessageId.Should().BeNull();
    }

    [Fact]
    public void Map_TextInPieces_JoinsThemAndPlacesEntitiesInUtf16Units()
    {
        // Act
        var message = MapMessage("""
            "text": [ "ignored: text_entities wins" ],
            "text_entities": [
              { "type": "plain", "text": "😀 see " },
              { "type": "text_link", "text": "this", "href": "https://example.org/a" },
              { "type": "plain", "text": " " },
              { "type": "mention_name", "text": "Bo", "user_id": 77 },
              { "type": "bold", "text": "!" },
              { "type": "sparkle", "text": "*" }
            ]
            """);

        // Assert
        message.Text.Should().Be("😀 see this Bo!*");
        message.Entities.Should().BeEquivalentTo(
        [
            new DtoTextEntity { Type = DtoTextEntityType.TextUrl, Offset = 7, Length = 4, Url = "https://example.org/a" },
            new DtoTextEntity { Type = DtoTextEntityType.MentionName, Offset = 12, Length = 2, UserId = "77" },
            new DtoTextEntity { Type = DtoTextEntityType.Bold, Offset = 14, Length = 1 },
            new DtoTextEntity { Type = DtoTextEntityType.Other, Offset = 15, Length = 1 },
        ], options => options.WithStrictOrdering());
        _diagnostics.UnknownEntityTypes.Should().Equal("sparkle");
    }

    [Theory]
    [InlineData("mention", DtoTextEntityType.Mention)]
    [InlineData("link", DtoTextEntityType.Url)]
    [InlineData("hashtag", DtoTextEntityType.Hashtag)]
    [InlineData("bot_command", DtoTextEntityType.BotCommand)]
    [InlineData("code", DtoTextEntityType.Code)]
    [InlineData("pre", DtoTextEntityType.Pre)]
    [InlineData("spoiler", DtoTextEntityType.Spoiler)]
    [InlineData("custom_emoji", DtoTextEntityType.CustomEmoji)]
    [InlineData("bold", DtoTextEntityType.Bold)]
    [InlineData("italic", DtoTextEntityType.Italic)]
    [InlineData("underline", DtoTextEntityType.Underline)]
    [InlineData("strikethrough", DtoTextEntityType.Strikethrough)]
    [InlineData("blockquote", DtoTextEntityType.Blockquote)]
    [InlineData("phone", DtoTextEntityType.Other)]
    public void Map_EntityType_MapsLikeTheLiveProvider(string type, DtoTextEntityType expected)
    {
        // Act
        var message = MapMessage($$"""
            "text_entities": [ { "type": "{{type}}", "text": "x", "document_id": "1", "language": "", "collapsed": false } ]
            """);

        // Assert
        message.Entities.Should().ContainSingle().Which.Type.Should().Be(expected);
        _diagnostics.UnknownEntityTypes.Should().BeEmpty();
    }

    [Theory]
    [InlineData("\"text\": \"plain string\"", "plain string")]
    [InlineData("\"text\": [ \"a \", { \"type\": \"bold\", \"text\": \"b\" } ]", "a b")]
    [InlineData("\"photo\": \"(File not included. Change data exporting settings to download.)\"", "")]
    public void Map_TextWithoutEntityList_IsStillRead(string extra, string expected)
    {
        // Act
        var message = MapMessage(extra);

        // Assert
        message.Text.Should().Be(expected);
    }

    [Theory]
    [InlineData("\"photo\": \"(File not included.)\", \"photo_file_size\": 137775, \"width\": 1200, \"height\": 900", DtoMediaType.Photo, 137775)]
    [InlineData("\"file\": \"(File not included.)\", \"file_size\": 36208, \"media_type\": \"sticker\", \"mime_type\": \"image/webp\"", DtoMediaType.Sticker, 36208)]
    [InlineData("\"file\": \"files/a.mp4\", \"file_size\": 5, \"media_type\": \"animation\", \"mime_type\": \"video/mp4\"", DtoMediaType.Gif, 5)]
    [InlineData("\"file\": \"files/a.mp4\", \"file_size\": 5, \"media_type\": \"video_file\", \"mime_type\": \"video/mp4\"", DtoMediaType.Video, 5)]
    [InlineData("\"file\": \"files/a.mp4\", \"file_size\": 5, \"media_type\": \"video_message\", \"mime_type\": \"video/mp4\"", DtoMediaType.VideoMsg, 5)]
    [InlineData("\"file\": \"files/a.ogg\", \"file_size\": 5, \"media_type\": \"voice_message\", \"mime_type\": \"audio/ogg\"", DtoMediaType.VoiceMsg, 5)]
    [InlineData("\"file\": \"files/a.mp3\", \"file_size\": 5, \"media_type\": \"audio_file\", \"mime_type\": \"audio/mpeg\"", DtoMediaType.Audio, 5)]
    [InlineData("\"file\": \"files/a.mp4\", \"file_size\": 5, \"mime_type\": \"video/mp4\"", DtoMediaType.Video, 5)]
    [InlineData("\"file\": \"files/a.pdf\", \"file_size\": 5, \"mime_type\": \"application/pdf\"", DtoMediaType.File, 5)]
    [InlineData("\"file\": \"files/a.bin\", \"file_size\": 5", DtoMediaType.File, 5)]
    [InlineData("\"file\": \"files/a.xyz\", \"file_size\": 5, \"media_type\": \"hologram\", \"mime_type\": \"video/x-holo\"", DtoMediaType.Video, 5)]
    [InlineData("\"location_information\": { \"latitude\": 1.5, \"longitude\": 2.5 }, \"live_location_period_seconds\": 60", DtoMediaType.Geo, 0)]
    [InlineData("\"contact_information\": { \"first_name\": \"A\", \"phone_number\": \"1\" }, \"contact_vcard\": \"(File not included.)\"", DtoMediaType.Contact, 0)]
    [InlineData("\"poll\": { \"question\": \"?\", \"closed\": false, \"total_voters\": 2, \"answers\": [] }", DtoMediaType.Poll, 0)]
    [InlineData("\"invoice_information\": \"{}\"", DtoMediaType.Other, 0)]
    [InlineData("\"giveaway_information\": { \"quantity\": 5 }", DtoMediaType.Other, 0)]
    [InlineData("\"paid_stars_amount\": 50", DtoMediaType.Other, 0)]
    [InlineData("\"reply_to_message_id\": 1", DtoMediaType.None, 0)]
    public void Map_Media_IsToldByTheKeysTheMessageHas(string extra, DtoMediaType expectedType, long expectedSize)
    {
        // Act
        var media = MapMessage(extra).Media;

        // Assert
        media.Type.Should().Be(expectedType);
        media.Size.Should().Be(expectedSize);
    }

    [Fact]
    public void Map_FileDetails_AreKept()
    {
        // Act
        var sticker = MapMessage("""
            "file": "(File not included.)", "file_name": "sticker.webp", "file_size": 9, "media_type": "sticker", "sticker_emoji": "🤖"
            """).Media;
        var voice = MapMessage("""
            "file": "(File not included.)", "file_size": 9, "media_type": "voice_message", "duration_seconds": 33
            """).Media;

        // Assert
        sticker.Should().Be(new DtoMedia { Type = DtoMediaType.Sticker, Size = 9, FileName = "sticker.webp", StickerAltEmoji = "🤖" });
        voice.Should().Be(new DtoMedia { Type = DtoMediaType.VoiceMsg, Size = 9, DurationSeconds = 33 });
    }

    [Fact]
    public void Map_Reactions_KeepCountsAndAttributeOnlyPeople()
    {
        // Act
        var reactions = MapMessage("""
            "reactions": [
              { "type": "emoji", "count": 3, "emoji": "👍", "recent": [
                  { "from": "A", "from_id": "user21", "date": "2024-01-01T10:00:00" },
                  { "from": "News", "from_id": "channel9", "date": "2024-01-01T10:00:01" },
                  { "from": "A", "from_id": "user21", "date": "2024-01-01T10:00:02" } ] },
              { "type": "custom_emoji", "count": 2, "document_id": "stickers/AnimatedSticker (4).tgs" },
              { "type": "custom_emoji", "count": 1, "document_id": "" },
              { "type": "custom_emoji", "count": 1, "document_id": "(unavailable)" },
              { "type": "paid", "count": 4 }
            ]
            """).Reactions;

        // Assert
        reactions.Should().BeEquivalentTo(
        [
            new DtoReaction { Emoji = "👍", Count = 3, ReactorUserIds = ["21"] },
            new DtoReaction { Emoji = ExportIds.Of("stickers/AnimatedSticker (4).tgs"), Count = 2, IsCustomEmoji = true, ReactorUserIds = [] },
            new DtoReaction { Emoji = DtoReaction.UnknownCustomEmoji, Count = 1, IsCustomEmoji = true, ReactorUserIds = [] },
            new DtoReaction { Emoji = DtoReaction.UnknownCustomEmoji, Count = 1, IsCustomEmoji = true, ReactorUserIds = [] },
            new DtoReaction { Emoji = "⭐", Count = 4, ReactorUserIds = [] },
        ], options => options.WithStrictOrdering());
    }

    [Theory]
    [InlineData("\"forwarded_from\": \"Fay Source\", \"forwarded_from_id\": \"user31\"", "31", "Fay Source")]
    [InlineData("\"forwarded_from\": \"Daily News\", \"forwarded_from_id\": \"channel32\"", "", "Daily News")]
    [InlineData("\"forwarded_from\": null", "", "")]
    public void Map_Forward_KeepsTheSourceAndHasNoOriginalDate(string extra, string expectedUserId, string expectedName)
    {
        // Act
        var forward = MapMessage(extra).ForwardInfo;

        // Assert
        forward.Should().BeEquivalentTo(new DtoForwardInfo { SourceUserId = expectedUserId, SourceName = expectedName });
    }

    [Fact]
    public void Map_Poll_KeepsItsQuestionItsVotesAndTheOwnersChoice()
    {
        // Act
        var media = MapMessage("""
            "poll": {
              "question": "Tonight?", "closed": true, "total_voters": 3,
              "answers": [ { "text": "Yes", "voters": 2, "chosen": true }, { "text": "No", "voters": 1, "chosen": false } ]
            }
            """).Media;

        // Assert
        media.Type.Should().Be(DtoMediaType.Poll);
        media.Poll.Should().BeEquivalentTo(new DtoPoll
        {
            Question = "Tonight?",
            IsClosed = true,
            TotalVoters = 3,
            Options =
            [
                new DtoPollOption { Text = "Yes", Voters = 2, IsChosen = true },
                new DtoPollOption { Text = "No", Voters = 1, IsChosen = false },
            ],
        });
    }

    [Fact]
    public void Map_PollWrittenInPieces_KeepsItsWords()
    {
        // Act
        var poll = MapMessage("""
            "poll": {
              "question": [ "Cinema ", { "type": "custom_emoji", "text": "🎬", "document_id": "(unavailable)" }, " tonight?" ],
              "closed": false, "total_voters": 1,
              "answers": [
                { "text": [ { "type": "custom_emoji", "text": "👍", "document_id": "" }, " yes" ], "voters": 1, "chosen": true },
                { "text": "No", "voters": 0, "chosen": false } ]
            }
            """).Media.Poll!;

        // Assert
        poll.Question.Should().Be("Cinema 🎬 tonight?");
        poll.Options!.Select(option => option.Text).Should().Equal("👍 yes", "No");
    }

    [Theory]
    [InlineData(12, 0, 0, null, null)]
    [InlineData(12, 9, 3, 9, 3)]
    [InlineData(3, 3, 0, 3, 0)]
    [InlineData(0, 0, 0, 0, 0)]
    public void Map_PollWhoseVotesTelegramKeepsBack_TellsNoneOfThem_ButHowManyVoted(int total, int yes, int no, int? expectedYes, int? expectedNo)
    {
        // Act
        var poll = MapMessage($$"""
            "poll": {
              "question": "Tonight?", "closed": false, "total_voters": {{total}},
              "answers": [ { "text": "Yes", "voters": {{yes}}, "chosen": false }, { "text": "No", "voters": {{no}}, "chosen": false } ]
            }
            """).Media.Poll!;

        // Assert
        poll.TotalVoters.Should().Be(total);
        poll.Options!.Select(option => option.Voters).Should().Equal(expectedYes, expectedNo);
    }

    [Fact]
    public void Map_ReplyBotAndSignature_AreKept()
    {
        // Act
        var message = MapMessage("""
            "reply_to_message_id": 55, "via_bot": "@vote", "author": "Ed Editor"
            """);

        // Assert
        message.ReplyToMessageId.Should().Be("55");
        message.ViaBotId.Should().Be("vote");
        message.ViaBotName.Should().Be("@vote");
        message.PostAuthor.Should().Be("Ed Editor");
    }

    [Theory]
    [InlineData(true, "channel4004", "55")]
    [InlineData(true, "channel5005", null)]
    [InlineData(false, "chat3003", "55")]
    [InlineData(false, "channel3003", null)]
    [InlineData(false, "channel4004", null)]
    public void Map_Reply_CountsOnlyWhenTheMessageAnsweredIsOfThisChat(bool inChannel, string repliedPeer, string? expected)
    {
        // Act
        var message = inChannel
            ? MapMessage($"\"reply_to_message_id\": 55, \"reply_to_peer_id\": \"{repliedPeer}\"", TelegramExportChatType.Channel, ChannelId)
            : MapMessage($"\"reply_to_message_id\": 55, \"reply_to_peer_id\": \"{repliedPeer}\"");

        // Assert
        message.ReplyToMessageId.Should().Be(expected);
    }

    [Fact]
    public void Map_ReplyToMessageZero_IsNoReply() =>
        MapMessage("\"reply_to_message_id\": 0").ReplyToMessageId.Should().BeNull();

    [Fact]
    public void Map_ChannelPost_HasNoAuthorUnlessAProfileSignedIt()
    {
        // Arrange
        const string ownPost = """
            { "id": 9, "type": "message", "date_unixtime": "1700000000", "from": "Daily News", "from_id": "channel4004", "text": "post" }
            """;

        // Act
        var own = Map(ownPost, TelegramExportChatType.Channel, ChannelId);
        var signed = Map(TelegramExportJson.Message(10, 11, "Ann Author"), TelegramExportChatType.Channel, ChannelId);

        // Assert
        own.Message.FromId.Should().BeEmpty();
        own.Message.IsPost.Should().BeTrue();
        own.AuthorUserId.Should().BeEmpty();
        signed.Message.FromId.Should().Be("11");
        signed.Message.IsPost.Should().BeTrue();
    }

    [Theory]
    [InlineData("\"discard_reason\": \"missed\"", DtoCallDiscardReason.Missed, 0)]
    [InlineData("\"discard_reason\": \"hangup\", \"duration_seconds\": 59", DtoCallDiscardReason.Hangup, 59)]
    [InlineData("\"discard_reason\": \"busy\"", DtoCallDiscardReason.Busy, 0)]
    [InlineData("\"discard_reason\": \"disconnect\", \"duration_seconds\": 7", DtoCallDiscardReason.Disconnect, 7)]
    [InlineData("\"discard_reason\": \"teleported\"", DtoCallDiscardReason.None, 0)]
    public void Map_PhoneCall_IsAnAudioCallAttributedToItsCaller(string extra, DtoCallDiscardReason expectedReason, int expectedDuration)
    {
        // Act
        var message = Map(TelegramExportJson.Service(6, "phone_call", 11, extra: extra)).Message;

        // Assert
        message.Call.Should().Be(new DtoCall { Type = DtoCallType.AudioCall, Duration = expectedDuration, DiscardReason = expectedReason });
        message.FromId.Should().Be("11");
        message.ServiceAction.Should().BeNull();
        message.Text.Should().BeEmpty();
    }

    [Fact]
    public void Map_GroupCall_IsItsStartWithoutADuration_AndItsEndWithOne()
    {
        // Act
        var started = Map(TelegramExportJson.Service(6, "group_call", 11)).Message;
        var ended = Map(TelegramExportJson.Service(7, "group_call", 12, extra: "\"duration\": 3265")).Message;

        // Assert
        started.Call.Should().Be(new DtoCall { Type = DtoCallType.GroupCallStart });
        started.FromId.Should().Be("11");
        ended.Call.Should().Be(new DtoCall { Type = DtoCallType.GroupCall, Duration = 3265 });
        ended.FromId.Should().Be("12");
    }

    [Theory]
    [InlineData("create_group", DtoMembershipEventType.Joined)]
    [InlineData("invite_members", DtoMembershipEventType.Joined)]
    [InlineData("remove_members", DtoMembershipEventType.Left)]
    public void Map_ActionNamingMembers_LeavesThemToBeMatchedLater(string action, DtoMembershipEventType expectedType)
    {
        // Act
        var mapped = Map(TelegramExportJson.Service(6, action, 11, "Ann Author", "\"members\": [ \"Bo Member\", null ]"));

        // Assert
        mapped.MemberNames.Should().Equal("Bo Member", null);
        mapped.Message.ServiceAction.Should().BeEquivalentTo(new DtoServiceAction { Type = expectedType, ActorUserId = "11", AffectedUserIds = [] });
        mapped.Message.FromId.Should().BeEmpty();
        mapped.AuthorUserId.Should().Be("11");
    }

    [Theory]
    [InlineData("join_group_by_link", "\"inviter\": \"Someone\"")]
    [InlineData("join_group_by_request", "")]
    [InlineData("join_group_via_community", "\"community_id\": 77")]
    public void Map_SelfJoinAndRename_NeedNoNames(string join, string extra)
    {
        // Act
        var joined = Map(TelegramExportJson.Service(6, join, 11, extra: extra));
        var renamed = Map(TelegramExportJson.Service(7, "edit_group_title", 11, extra: "\"title\": \"New name\""));

        // Assert
        joined.MemberNames.Should().BeNull();
        joined.Message.ServiceAction.Should().BeEquivalentTo(
            new DtoServiceAction { Type = DtoMembershipEventType.Joined, ActorUserId = "11", AffectedUserIds = ["11"] });
        renamed.Message.ServiceAction.Should().BeEquivalentTo(
            new DtoServiceAction { Type = DtoMembershipEventType.TitleChanged, ActorUserId = "11", NewTitle = "New name", AffectedUserIds = [] });
    }

    [Theory]
    [InlineData("pin_message", "\"message_id\": 3", DtoServiceEventKind.Pinned, null)]
    [InlineData("edit_group_photo", "\"photo\": \"(File not included.)\", \"width\": 640", DtoServiceEventKind.ChatPhotoChanged, null)]
    [InlineData("delete_group_photo", "", DtoServiceEventKind.ChatPhotoRemoved, null)]
    [InlineData("edit_chat_theme", "\"emoticon\": \"📚\"", DtoServiceEventKind.ThemeChanged, "📚")]
    [InlineData("set_chat_wallpaper", "", DtoServiceEventKind.WallpaperChanged, null)]
    [InlineData("set_same_chat_wallpaper", "\"message_id\": 3", DtoServiceEventKind.WallpaperChanged, null)]
    [InlineData("set_messages_ttl", "\"period\": 86400", DtoServiceEventKind.AutoDeleteTimerChanged, "86400")]
    [InlineData("send_premium_gift", "\"cost\": \"$9\"", DtoServiceEventKind.Gift, "GiftPremium")]
    [InlineData("gift_code_prize", "", DtoServiceEventKind.Gift, "GiftCode")]
    [InlineData("send_stars_gift", "", DtoServiceEventKind.Gift, "GiftStars")]
    [InlineData("send_ton_gift", "", DtoServiceEventKind.Gift, "GiftTon")]
    [InlineData("send_star_gift", "\"stars\": 50", DtoServiceEventKind.Gift, "StarGift")]
    [InlineData("stars_prize", "\"stars\": 50", DtoServiceEventKind.Gift, "PrizeStars")]
    [InlineData("boost_apply", "\"boosts\": 4", DtoServiceEventKind.Boost, "4")]
    [InlineData("take_screenshot", "", DtoServiceEventKind.Screenshot, null)]
    [InlineData("joined_telegram", "", DtoServiceEventKind.ContactJoined, null)]
    [InlineData("clear_history", "", DtoServiceEventKind.HistoryCleared, null)]
    [InlineData("score_in_game", "\"score\": 120", DtoServiceEventKind.GameScore, "120")]
    [InlineData("invite_to_group_call", "\"members\": [ \"Bo Member\" ]", DtoServiceEventKind.GroupCallInvite, null)]
    [InlineData("group_call_scheduled", "\"schedule_date\": 1700000000", DtoServiceEventKind.GroupCallScheduled, null)]
    [InlineData("migrate_to_supergroup", "", DtoServiceEventKind.ChatUpgraded, null)]
    [InlineData("migrate_from_group", "\"title\": \"Team\"", DtoServiceEventKind.ChatUpgraded, null)]
    [InlineData("topic_created", "\"title\": \"Trips\"", DtoServiceEventKind.TopicCreated, "Trips")]
    [InlineData("topic_edit", "\"new_title\": \"Trips\"", DtoServiceEventKind.TopicEdited, null)]
    [InlineData("send_payment", "\"amount\": 500", DtoServiceEventKind.Payment, "PaymentSent")]
    [InlineData("refunded_payment", "\"amount\": 500", DtoServiceEventKind.Payment, "PaymentRefunded")]
    [InlineData("suggest_profile_photo", "", DtoServiceEventKind.Other, "SuggestProfilePhoto")]
    public void Map_ChatEvent_IsOfTheKindTheLiveProviderGives_AndNoOnesMessage(
        string action, string extra, DtoServiceEventKind expectedKind, string? expectedValue)
    {
        // Act
        var mapped = Map(TelegramExportJson.Service(6, action, 11, extra: extra));

        // Assert
        mapped.Message.Should().BeEquivalentTo(
            ExportMessages.Event("6", mapped.Message.Date, action: null), options => options.ComparingByMembers<DtoMessage>().Excluding(message => message.ServiceEvent));
        mapped.Message.ServiceEvent.Should().BeEquivalentTo(new DtoServiceEvent
        {
            Kind = expectedKind,
            ActorUserId = "11",
            TargetMessageId = expectedKind == DtoServiceEventKind.Pinned ? "3" : null,
            Value = expectedValue,
        });
        mapped.AuthorUserId.Should().Be("11", "the one who did it is still a member of the chat");
        _diagnostics.UnknownActions.Should().BeEmpty();
    }

    [Fact]
    public void Map_ActionTheAppDoesNotKnow_IsAnEventUnderItsOwnName_AndReported()
    {
        // Act
        var mapped = Map(TelegramExportJson.Service(8, "summon_dragon", actorUserId: null, extra: "\"scales\": 9"));

        // Assert
        mapped.Message.FromId.Should().BeEmpty();
        mapped.AuthorUserId.Should().BeEmpty();
        mapped.Message.ServiceEvent.Should().BeEquivalentTo(new DtoServiceEvent { Kind = DtoServiceEventKind.Other, Value = "SummonDragon" });
        _diagnostics.UnknownActions.Should().Equal("summon_dragon");
    }

    [Theory]
    [InlineData("\"information_text\": \"The quiz is over\"", "The quiz is over")]
    [InlineData("\"text\": \"\"", null)]
    public void Map_ServiceLineWithoutAnAction_IsTheWordsItHasInstead(string extra, string? expectedWords)
    {
        // Act
        var message = Map($$"""
            { "id": 6, "type": "service", "date_unixtime": "1700000000", "actor": "Quiz bot", "actor_id": "user21", {{extra}} }
            """).Message;

        // Assert
        message.FromId.Should().BeEmpty();
        message.ServiceEvent.Should().BeEquivalentTo(
            expectedWords is null ? null : new DtoServiceEvent { Kind = DtoServiceEventKind.CustomAction, ActorUserId = "21", Value = expectedWords });
    }

    [Theory]
    [InlineData("""{ "type": "message", "date_unixtime": "1700000000", "from_id": "user1" }""")]
    [InlineData("""{ "id": 1, "type": "message", "from_id": "user1" }""")]
    [InlineData("""{ "id": 1, "type": "message", "date_unixtime": "soon", "from_id": "user1" }""")]
    [InlineData("""[ 1, 2 ]""")]
    [InlineData("""17""")]
    public void Map_MessageWithoutIdOrTime_IsDropped(string json)
    {
        // Act
        var mapped = TryMap(json);

        // Assert
        mapped.Should().BeNull();
    }

    [Fact]
    public void Map_UnknownMessageTypeAndKeys_AreReadAsAMessage()
    {
        // Act
        var mapped = Map("""
            { "id": -12, "type": "hologram", "date_unixtime": "1700000000", "from": "A", "from_id": "user1",
              "text": "x", "beam": { "angle": [ 1, 2 ] } }
            """);

        // Assert
        mapped.Message.MessageId.Should().Be("-12");
        mapped.Message.Text.Should().Be("x");
        _diagnostics.UnknownMessageTypes.Should().Equal("hologram");
    }
}
