using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public class MessageMappingExtensionsTests
{
    [Fact]
    public void ToDto_Message_MapsTextMetadataMediaReplyAndReactions()
    {
        // Arrange
        var message = new Message
        {
            id = 12,
            from_id = new PeerUser { user_id = 5 },
            peer_id = new PeerUser { user_id = 6 },
            message = "hello",
            date = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            edit_date = new DateTime(2025, 1, 2, 0, 0, 0, DateTimeKind.Utc),
            media = new MessageMediaGeo(),
            reply_to = new MessageReplyHeader { reply_to_msg_id = 11 },
            reactions = new MessageReactions
            {
                results = [ThumbsUp(2)]
            },
        };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.MessageId.Should().Be("12");
        dto.FromId.Should().Be("5");
        dto.Text.Should().Be("hello");
        dto.Media.Type.Should().Be(DtoMediaType.Geo);
        dto.ReplyToMessageId.Should().Be("11");
        dto.EditDate.Should().Be(message.edit_date);
        dto.Reactions.Should().ContainSingle(r => r.Emoji == "👍" && r.Count == 2);
        // No recent_reactions supplied, so the reactor-identity step must still fetch the reactors.
        dto.Reactions[0].ReactorUserIds.Should().BeEmpty();
        dto.ReactorsFetched.Should().BeFalse();
    }

    public static TheoryData<MessageReplyHeader, string?> Replies => new()
    {
        { new MessageReplyHeader { reply_to_msg_id = 11 }, "11" },
        { new MessageReplyHeader { reply_to_msg_id = 11, reply_to_peer_id = new PeerChat { chat_id = 10 } }, "11" },
        { new MessageReplyHeader { reply_to_msg_id = 11, reply_to_peer_id = new PeerChat { chat_id = 99 } }, null },
        { new MessageReplyHeader { reply_to_msg_id = 11, reply_to_peer_id = new PeerUser { user_id = 10 } }, null },
        { new MessageReplyHeader { quote_text = "a quote from a chat one cannot see" }, null },
        // In a supergroup with topics: a message that answers no other one, and one that does.
        { new MessageReplyHeader { reply_to_msg_id = 11, flags = MessageReplyHeader.Flags.forum_topic }, null },
        {
            new MessageReplyHeader
            {
                reply_to_msg_id = 11,
                reply_to_top_id = 3,
                flags = MessageReplyHeader.Flags.forum_topic | MessageReplyHeader.Flags.has_reply_to_top_id,
            },
            "11"
        },
    };

    [Theory]
    [MemberData(nameof(Replies), DisableDiscoveryEnumeration = true)]
    public void ToDto_Message_TakesAReplyOnlyToAMessageOfItsOwnChat(MessageReplyHeader reply, string? repliedId)
    {
        // Arrange
        var message = new Message { id = 12, peer_id = new PeerChat { chat_id = 10 }, reply_to = reply };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.ReplyToMessageId.Should().Be(repliedId);
    }

    [Fact]
    public void ToDto_Message_InlineReactorsFullyAttributed_MarksReactorsFetched()
    {
        // Arrange — recent_reactions accounts for every reaction (attributed == Σ Count), so no follow-up fetch is needed.
        var message = new Message
        {
            id = 12,
            peer_id = new PeerChat { chat_id = 10 },
            reactions = new MessageReactions
            {
                results = [ThumbsUp(2)],
                recent_reactions = [Reactor(7, "👍"), Reactor(8, "👍")],
            },
        };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.ReactorsFetched.Should().BeTrue();
        dto.Reactions.Should().ContainSingle().Which.ReactorUserIds.Should().Equal("7", "8");
    }

    [Fact]
    public void ToDto_Message_InlineReactorsTruncated_StoresPartialButLeavesUnmarked()
    {
        // Arrange — recent_reactions is capped: only 2 of 3 reactors are inlined, so the harvest is incomplete.
        var message = new Message
        {
            id = 12,
            peer_id = new PeerChat { chat_id = 10 },
            reactions = new MessageReactions
            {
                results = [ThumbsUp(3)],
                recent_reactions = [Reactor(7, "👍"), Reactor(8, "👍")],
            },
        };

        // Act
        var dto = message.ToDto();

        // Assert — partial data is kept (strictly more than before), but the message still needs the full fetch.
        dto.ReactorsFetched.Should().BeFalse();
        dto.Reactions.Should().ContainSingle().Which.ReactorUserIds.Should().Equal("7", "8");
    }

    [Fact]
    public void ToDto_Message_InlineReactorsAllAnonymous_LeavesEmptyAndUnmarked()
    {
        // Arrange — a channel/anonymous reactor cannot be tied to a member, so nothing is harvested.
        var message = new Message
        {
            id = 12,
            peer_id = new PeerChat { chat_id = 10 },
            reactions = new MessageReactions
            {
                results = [ThumbsUp(1)],
                recent_reactions =
                [
                    new MessagePeerReaction { peer_id = new PeerChannel { channel_id = 42 }, reaction = new ReactionEmoji { emoticon = "👍" } },
                ],
            },
        };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.ReactorsFetched.Should().BeFalse();
        dto.Reactions.Should().ContainSingle().Which.ReactorUserIds.Should().BeEmpty();
    }

    [Fact]
    public void ToDto_Message_InlineReactorsAcrossEmojis_AttributedPerEmojiAndMarked()
    {
        // Arrange — reactors span a standard and a custom emoji; each id lands in its own bucket and all are accounted for.
        var message = new Message
        {
            id = 12,
            peer_id = new PeerChat { chat_id = 10 },
            reactions = new MessageReactions
            {
                results =
                [
                    ThumbsUp(1),
                    new ReactionCount { reaction = new ReactionCustomEmoji { document_id = 555 }, count = 1 },
                ],
                recent_reactions =
                [
                    Reactor(7, "👍"),
                    new MessagePeerReaction { peer_id = new PeerUser { user_id = 9 }, reaction = new ReactionCustomEmoji { document_id = 555 } },
                ],
            },
        };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.ReactorsFetched.Should().BeTrue();
        dto.Reactions.Should().SatisfyRespectively(
            standard =>
            {
                standard.Emoji.Should().Be("👍");
                standard.IsCustomEmoji.Should().BeFalse();
                standard.ReactorUserIds.Should().Equal("7");
            },
            custom =>
            {
                custom.Emoji.Should().Be("555");
                custom.IsCustomEmoji.Should().BeTrue();
                custom.ReactorUserIds.Should().Equal("9");
            });
    }

    [Fact]
    public void ToDto_Message_WithEditHideFlag_DoesNotSetEditDate()
    {
        // Arrange: Telegram bumps edit_date for server-side changes (e.g. reactions) and sets edit_hide so it is not a real edit.
        var message = new Message
        {
            id = 12,
            from_id = new PeerUser { user_id = 5 },
            peer_id = new PeerUser { user_id = 6 },
            message = "hello",
            date = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            edit_date = new DateTime(2025, 1, 2, 0, 0, 0, DateTimeKind.Utc),
            flags = Message.Flags.edit_hide,
        };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.EditDate.Should().BeNull();
    }

    [Fact]
    public void ToDto_PrivateOutgoingMessageWithoutFromId_UsesCurrentUserId()
    {
        // Arrange
        var message = new Message
        {
            id = 12,
            peer_id = new PeerUser { user_id = 6 },
            flags = Message.Flags.out_,
        };

        // Act
        var dto = message.ToDto(currentUserId: 99);

        // Assert
        dto.FromId.Should().Be("99");
    }

    [Theory]
    [InlineData(false, 99, "6")]
    [InlineData(true, 99, "99")]
    [InlineData(true, 0, "")]
    public void ToDto_PrivateMessageWithoutFromId_AttributesMessageAndServiceMessageAlike(bool isOutgoing, long currentUserId, string expectedFromId)
    {
        // Arrange
        var message = new Message
        {
            id = 12,
            peer_id = new PeerUser { user_id = 6 },
            flags = isOutgoing ? Message.Flags.out_ : default,
        };
        var serviceMessage = new MessageService
        {
            id = 13,
            peer_id = new PeerUser { user_id = 6 },
            flags = isOutgoing ? MessageService.Flags.out_ : default,
            action = new MessageActionPhoneCall { duration = 5 },
        };

        // Act
        var messageDto = message.ToDto(currentUserId);
        var serviceDto = serviceMessage.ToDto(currentUserId);

        // Assert
        messageDto.FromId.Should().Be(expectedFromId);
        serviceDto.FromId.Should().Be(expectedFromId);
    }

    [Fact]
    public void ToDto_ForwardedMessage_ResolvesSourceUserThroughNameResolver()
    {
        // Arrange
        var forwardDate = new DateTime(2024, 12, 24, 18, 0, 0, DateTimeKind.Utc);
        var message = new Message
        {
            id = 12,
            from_id = new PeerUser { user_id = 5 },
            peer_id = new PeerUser { user_id = 6 },
            fwd_from = new MessageFwdHeader { from_id = new PeerUser { user_id = 42 }, date = forwardDate },
        };
        var resolver = new PeerNameResolver(
            new Dictionary<long, User> { [42] = new() { id = 42, first_name = "Ada", last_name = "Lovelace" } },
            chats: null);

        // Act
        var dto = message.ToDto(currentUserId: 0, resolver);

        // Assert
        dto.IsForwarded.Should().BeTrue();
        dto.ForwardInfo.Should().NotBeNull();
        dto.ForwardInfo!.SourceUserId.Should().Be("42");
        dto.ForwardInfo!.SourceName.Should().Be("Ada Lovelace");
        dto.ForwardInfo.OriginalDate.Should().Be(forwardDate);
    }

    [Fact]
    public void ToDto_SupergroupMessageWithoutFromId_IsOfTheGroupItself_ButAChannelPostIsOfNoOne()
    {
        // Arrange
        var peer = new PeerChannel { channel_id = 600 };
        var ofTheGroup = new Message { id = 1, peer_id = peer, message = "from an anonymous admin" };
        var ofAChannelOfTheirs = new Message { id = 2, peer_id = peer, from_id = new PeerChannel { channel_id = 700 } };
        var post = new Message { id = 3, peer_id = peer, flags = Message.Flags.post };

        // Act & Assert
        ofTheGroup.ToDto().FromId.Should().Be("600");
        ofAChannelOfTheirs.ToDto().FromId.Should().Be("700");
        post.ToDto().FromId.Should().BeEmpty();
    }

    [Fact]
    public void ToDto_ForwardedFromHiddenAccount_UsesFromName()
    {
        // Arrange — a hidden original author arrives as from_name with no peer.
        var message = new Message
        {
            id = 12,
            peer_id = new PeerUser { user_id = 6 },
            fwd_from = new MessageFwdHeader { from_name = "Hidden Author", date = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
        };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.ForwardInfo!.SourceUserId.Should().BeEmpty();
        dto.ForwardInfo!.SourceName.Should().Be("Hidden Author");
    }

    [Fact]
    public void ToDto_ForwardedFromChat_ResolvesTitleAndLeavesSourceUserIdEmpty()
    {
        // Arrange
        var message = new Message
        {
            id = 12,
            peer_id = new PeerUser { user_id = 6 },
            fwd_from = new MessageFwdHeader { from_id = new PeerChat { chat_id = 10 } },
        };
        var resolver = new PeerNameResolver(
            users: null,
            new Dictionary<long, ChatBase> { [10] = new Chat { id = 10, title = "Group" } });

        // Act
        var dto = message.ToDto(currentUserId: 0, resolver);

        // Assert
        dto.ForwardInfo!.SourceUserId.Should().BeEmpty();
        dto.ForwardInfo!.SourceName.Should().Be("Group");
    }

    [Fact]
    public void ToDto_ForwardedWithoutResolver_YieldsEmptySourceNameWithoutThrowing()
    {
        // Arrange
        var message = new Message
        {
            id = 12,
            peer_id = new PeerUser { user_id = 6 },
            fwd_from = new MessageFwdHeader { from_id = new PeerUser { user_id = 42 } },
        };

        // Act
        var dto = message.ToDto();

        // Assert — partial data: the id survives, the display name does not.
        dto.ForwardInfo!.SourceUserId.Should().Be("42");
        dto.ForwardInfo!.SourceName.Should().BeEmpty();
    }

    [Fact]
    public void ToDto_NotForwardedMessage_HasNoForwardInfo()
    {
        // Arrange
        var message = new Message { id = 12, peer_id = new PeerUser { user_id = 6 } };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.IsForwarded.Should().BeFalse();
        dto.ForwardInfo.Should().BeNull();
    }

    [Fact]
    public void ToDto_MessageEntities_MapsKnownTypesAndPayloads()
    {
        // Arrange
        var message = new Message
        {
            id = 12,
            peer_id = new PeerUser { user_id = 6 },
            message = "@user check https://example.invalid #tag",
            entities =
            [
                new MessageEntityMentionName { offset = 0, length = 5, user_id = 42 },
                new MessageEntityTextUrl { offset = 6, length = 5, url = "https://example.invalid/target" },
                new MessageEntityHashtag { offset = 12, length = 4 },
                new MessageEntityPhone { offset = 0, length = 1 },
            ],
        };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.Entities.Should().HaveCount(4);
        dto.Entities[0].Type.Should().Be(DtoTextEntityType.MentionName);
        dto.Entities[0].UserId.Should().Be("42");
        dto.Entities[0].Offset.Should().Be(0);
        dto.Entities[0].Length.Should().Be(5);
        dto.Entities[1].Type.Should().Be(DtoTextEntityType.TextUrl);
        dto.Entities[1].Url.Should().Be("https://example.invalid/target");
        dto.Entities[2].Type.Should().Be(DtoTextEntityType.Hashtag);
        // Entities the statistics do not use fold into Other without logging.
        dto.Entities[3].Type.Should().Be(DtoTextEntityType.Other);
    }

    public static TheoryData<MessageEntity, DtoTextEntityType> Entities => new()
    {
        { new MessageEntityMention(), DtoTextEntityType.Mention },
        { new MessageEntityUrl(), DtoTextEntityType.Url },
        { new MessageEntityBotCommand(), DtoTextEntityType.BotCommand },
        { new MessageEntityCode(), DtoTextEntityType.Code },
        { new MessageEntityPre(), DtoTextEntityType.Pre },
        { new MessageEntitySpoiler(), DtoTextEntityType.Spoiler },
        { new MessageEntityCustomEmoji(), DtoTextEntityType.CustomEmoji },
        { new MessageEntityBold(), DtoTextEntityType.Bold },
        { new MessageEntityItalic(), DtoTextEntityType.Italic },
        { new MessageEntityUnderline(), DtoTextEntityType.Underline },
        { new MessageEntityStrike(), DtoTextEntityType.Strikethrough },
        { new MessageEntityBlockquote(), DtoTextEntityType.Blockquote },
    };

    [Theory]
    [MemberData(nameof(Entities), DisableDiscoveryEnumeration = true)]
    public void ToDto_MessageEntity_KeepsItsKind(MessageEntity entity, DtoTextEntityType expected)
    {
        // Arrange
        var message = new Message { id = 12, peer_id = new PeerUser { user_id = 6 }, message = "text", entities = [entity] };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.Entities.Should().ContainSingle().Which.Type.Should().Be(expected);
    }

    public static TheoryData<MessageAction, DtoServiceEventKind, string?> ServiceEvents => new()
    {
        { new MessageActionPinMessage(), DtoServiceEventKind.Pinned, null },
        { new MessageActionChatEditPhoto(), DtoServiceEventKind.ChatPhotoChanged, null },
        { new MessageActionChatDeletePhoto(), DtoServiceEventKind.ChatPhotoRemoved, null },
        { new MessageActionSetChatTheme { theme = new ChatTheme { emoticon = "🌲" } }, DtoServiceEventKind.ThemeChanged, "🌲" },
        { new MessageActionSetChatWallPaper(), DtoServiceEventKind.WallpaperChanged, null },
        { new MessageActionSetMessagesTTL { period = 86_400 }, DtoServiceEventKind.AutoDeleteTimerChanged, "86400" },
        { new MessageActionGiftPremium(), DtoServiceEventKind.Gift, "GiftPremium" },
        { new MessageActionStarGift(), DtoServiceEventKind.Gift, "StarGift" },
        { new MessageActionBoostApply { boosts = 3 }, DtoServiceEventKind.Boost, "3" },
        { new MessageActionScreenshotTaken(), DtoServiceEventKind.Screenshot, null },
        { new MessageActionContactSignUp(), DtoServiceEventKind.ContactJoined, null },
        { new MessageActionHistoryClear(), DtoServiceEventKind.HistoryCleared, null },
        { new MessageActionGameScore { score = 120 }, DtoServiceEventKind.GameScore, "120" },
        { new MessageActionInviteToGroupCall(), DtoServiceEventKind.GroupCallInvite, null },
        { new MessageActionGroupCallScheduled(), DtoServiceEventKind.GroupCallScheduled, null },
        { new MessageActionChatMigrateTo(), DtoServiceEventKind.ChatUpgraded, null },
        { new MessageActionChannelMigrateFrom(), DtoServiceEventKind.ChatUpgraded, null },
        { new MessageActionTopicCreate { title = "Routes" }, DtoServiceEventKind.TopicCreated, "Routes" },
        { new MessageActionTopicEdit(), DtoServiceEventKind.TopicEdited, null },
        { new MessageActionCustomAction { message = "The bot greets you" }, DtoServiceEventKind.CustomAction, "The bot greets you" },
        { new MessageActionPaymentSent(), DtoServiceEventKind.Payment, "PaymentSent" },
        { new MessageActionWebViewDataSent(), DtoServiceEventKind.Other, "WebViewDataSent" },
    };

    [Theory]
    [MemberData(nameof(ServiceEvents), DisableDiscoveryEnumeration = true)]
    public void ToDto_ServiceLine_TellsWhatHappened(MessageAction action, DtoServiceEventKind kind, string? value)
    {
        // Arrange
        var message = new MessageService { id = 13, from_id = new PeerUser { user_id = 5 }, peer_id = new PeerChat { chat_id = 10 }, action = action };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.ServiceEvent.Should().BeEquivalentTo(new { Kind = kind, Value = value, ActorUserId = "5", TargetMessageId = (string?)null });
    }

    [Fact]
    public void ToDto_Pin_NamesThePinnedMessage()
    {
        // Arrange
        var message = new MessageService
        {
            id = 13,
            peer_id = new PeerChat { chat_id = 10 },
            action = new MessageActionPinMessage(),
            reply_to = new MessageReplyHeader { reply_to_msg_id = 11 },
        };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.ServiceEvent!.TargetMessageId.Should().Be("11");
    }

    [Fact]
    public void ToDto_ServiceLineWithoutAnAction_TellsNothing()
    {
        // Arrange
        var message = new MessageService { id = 13, peer_id = new PeerChat { chat_id = 10 } };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.ServiceEvent.Should().BeNull();
        dto.ServiceAction.Should().BeNull();
    }

    [Fact]
    public void ToDto_PaidAndUnknownReactions_HaveASignOfTheirOwn()
    {
        // Arrange
        var message = new Message
        {
            id = 12,
            peer_id = new PeerChat { chat_id = 10 },
            reactions = new MessageReactions
            {
                results = [new ReactionCount { reaction = new ReactionPaid(), count = 4 }, new ReactionCount { count = 1 }],
            },
        };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.Reactions.Should().BeEquivalentTo(
            [new { Emoji = DtoReaction.PaidStarEmoji, Count = 4 }, new { Emoji = DtoReaction.UnknownEmoji, Count = 1 }],
            options => options.WithStrictOrdering());
    }

    [Fact]
    public void ToDto_MessageWithoutEntities_MapsEmptyList()
    {
        // Arrange
        var message = new Message { id = 12, peer_id = new PeerUser { user_id = 6 } };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.Entities.Should().BeEmpty();
    }

    [Fact]
    public void ToDto_Message_MapsViaBotAlbumAndPinnedMetadata()
    {
        // Arrange
        var message = new Message
        {
            id = 12,
            peer_id = new PeerUser { user_id = 6 },
            via_bot_id = 99,
            grouped_id = 777,
            flags = Message.Flags.pinned,
        };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.ViaBotId.Should().Be("99");
        dto.GroupedId.Should().Be("777");
        dto.IsPinned.Should().BeTrue();
    }

    [Fact]
    public void ToDto_MessageWithoutViaBotAlbumOrPin_UsesEmptyDefaults()
    {
        // Arrange
        var message = new Message { id = 12, peer_id = new PeerUser { user_id = 6 } };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.ViaBotId.Should().BeEmpty();
        dto.GroupedId.Should().BeEmpty();
        dto.IsPinned.Should().BeFalse();
    }

    [Fact]
    public void ToDto_ChannelPost_MapsViewsForwardsCommentsAuthorAndPostFlag()
    {
        // Arrange — a channel post with view/forward counters and a linked comment section.
        var message = new Message
        {
            id = 88,
            peer_id = new PeerChannel { channel_id = 500 },
            message = "Breaking",
            flags = Message.Flags.post | Message.Flags.has_views | Message.Flags.has_replies | Message.Flags.has_post_author,
            views = 10000,
            forwards = 25,
            post_author = "Editor",
            replies = new MessageReplies { flags = MessageReplies.Flags.comments, replies = 42, channel_id = 900 },
        };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.IsPost.Should().BeTrue();
        dto.Views.Should().Be(10000);
        dto.ForwardsCount.Should().Be(25);
        dto.CommentsCount.Should().Be(42);
        dto.PostAuthor.Should().Be("Editor");
    }

    [Fact]
    public void ToDto_ChannelPostWithEmptyCommentSection_MapsZeroComments()
    {
        // Arrange — the comment section exists but has no comments yet.
        var message = new Message
        {
            id = 89,
            peer_id = new PeerChannel { channel_id = 500 },
            flags = Message.Flags.post | Message.Flags.has_views | Message.Flags.has_replies,
            views = 5,
            replies = new MessageReplies { flags = MessageReplies.Flags.comments, replies = 0 },
        };

        // Act
        var dto = message.ToDto();

        // Assert — 0 means "section exists, empty" (distinct from null "no section").
        dto.CommentsCount.Should().Be(0);
    }

    [Fact]
    public void ToDto_DialogMessage_LeavesChannelCountersDormant()
    {
        // Arrange — a plain dialog message carries none of the channel-post flags.
        var message = new Message { id = 12, peer_id = new PeerUser { user_id = 6 } };

        // Act
        var dto = message.ToDto();

        // Assert
        dto.IsPost.Should().BeFalse();
        dto.Views.Should().BeNull();
        dto.ForwardsCount.Should().BeNull();
        dto.CommentsCount.Should().BeNull();
        dto.PostAuthor.Should().BeEmpty();
    }

    [Theory]
    [InlineData(typeof(PhoneCallDiscardReasonMissed), DtoCallDiscardReason.Missed)]
    [InlineData(typeof(PhoneCallDiscardReasonBusy), DtoCallDiscardReason.Busy)]
    [InlineData(typeof(PhoneCallDiscardReasonHangup), DtoCallDiscardReason.Hangup)]
    [InlineData(typeof(PhoneCallDiscardReasonDisconnect), DtoCallDiscardReason.Disconnect)]
    public void ToDto_PhoneCallDiscardReason_MapsEnumValue(Type reasonType, DtoCallDiscardReason expected)
    {
        // Arrange
        var serviceMessage = new MessageService
        {
            id = 13,
            from_id = new PeerUser { user_id = 5 },
            peer_id = new PeerUser { user_id = 6 },
            action = new MessageActionPhoneCall { reason = (PhoneCallDiscardReason)Activator.CreateInstance(reasonType)! },
        };

        // Act
        var dto = serviceMessage.ToDto();

        // Assert
        dto.Call.DiscardReason.Should().Be(expected);
    }

    [Fact]
    public void ToDto_MessageServiceGroupCallEnded_MapsGroupCallAndKeepsAttribution()
    {
        // Arrange — the "ended" service message is the only group-call variant carrying a duration.
        var serviceMessage = new MessageService
        {
            id = 14,
            from_id = new PeerUser { user_id = 5 },
            peer_id = new PeerChat { chat_id = 10 },
            action = new MessageActionGroupCall { flags = MessageActionGroupCall.Flags.has_duration, duration = 300 },
        };

        // Act
        var dto = serviceMessage.ToDto();

        // Assert — like phone calls, group calls stay attributed and form no membership action.
        dto.Call.Type.Should().Be(DtoCallType.GroupCall);
        dto.Call.Duration.Should().Be(300);
        dto.ServiceAction.Should().BeNull();
        dto.FromId.Should().Be("5");
    }

    [Fact]
    public void ToDto_MessageServiceGroupCallStarted_IsTheStartOfItsStartersCall()
    {
        // Arrange — the start has no duration: the end of the same call comes as a message of its own.
        var serviceMessage = new MessageService
        {
            id = 15,
            from_id = new PeerUser { user_id = 5 },
            peer_id = new PeerChat { chat_id = 10 },
            action = new MessageActionGroupCall(),
        };

        // Act
        var dto = serviceMessage.ToDto();

        // Assert
        dto.Call.Type.Should().Be(DtoCallType.GroupCallStart);
        dto.Call.Duration.Should().Be(0);
        dto.FromId.Should().Be("5");
        dto.ServiceEvent.Should().BeNull();
    }

    [Theory]
    [InlineData(typeof(MessageActionPinMessage))]
    [InlineData(typeof(MessageActionChatDeletePhoto))]
    [InlineData(typeof(MessageActionHistoryClear))]
    [InlineData(typeof(MessageActionScreenshotTaken))]
    [InlineData(typeof(MessageActionSetMessagesTTL))]
    [InlineData(typeof(MessageActionGameScore))]
    public void ToDto_ServiceLineOfNeitherACallNorAMemberEvent_IsNoOnesMessage(Type actionType)
    {
        // Arrange
        var serviceMessage = new MessageService
        {
            id = 16,
            from_id = new PeerUser { user_id = 5 },
            peer_id = new PeerChat { chat_id = 10 },
            action = (MessageAction)Activator.CreateInstance(actionType)!,
        };

        // Act
        var dto = serviceMessage.ToDto();

        // Assert
        dto.FromId.Should().BeEmpty();
        dto.ServiceAction.Should().BeNull();
        dto.Call.Type.Should().Be(DtoCallType.None);
        dto.MessageId.Should().Be("16");
    }

    [Fact]
    public void ToDto_PrivateServiceLineWithoutFromId_IsNoOnesMessageEither()
    {
        // Arrange
        var serviceMessage = new MessageService
        {
            id = 17,
            peer_id = new PeerUser { user_id = 6 },
            flags = MessageService.Flags.out_,
            action = new MessageActionScreenshotTaken(),
        };

        // Act
        var dto = serviceMessage.ToDto(currentUserId: 99);

        // Assert
        dto.FromId.Should().BeEmpty();
    }

    [Theory]
    [InlineData(typeof(MessageActionChannelMigrateFrom))]
    [InlineData(typeof(MessageActionPinMessage))]
    [InlineData(typeof(MessageActionChatEditTitle))]
    public void ToDto_AnEventOfTheSupergroupItself_NamesNoActor_WhileAPersonsNamesThem(Type actionType)
    {
        // Arrange
        var peer = new PeerChannel { channel_id = 600 };
        MessageService Event(Peer? from) =>
            new() { id = 18, from_id = from, peer_id = peer, action = (MessageAction)Activator.CreateInstance(actionType)! };

        // Act & Assert
        ActorOf(Event(from: null)).Should().BeNullOrEmpty();
        ActorOf(Event(new PeerChannel { channel_id = 700 })).Should().BeNullOrEmpty();
        ActorOf(Event(new PeerUser { user_id = 5 })).Should().Be("5");

        static string? ActorOf(MessageService serviceMessage)
        {
            var dto = serviceMessage.ToDto()!;
            return dto.ServiceAction is { } action ? action.ActorUserId : dto.ServiceEvent!.ActorUserId;
        }
    }

    [Fact]
    public void ToDto_APrivateServiceLineWithoutFromId_NamesThePersonWhoActed()
    {
        // Arrange
        var serviceMessage = new MessageService { id = 19, peer_id = new PeerUser { user_id = 6 }, action = new MessageActionPinMessage() };

        // Act & Assert
        serviceMessage.ToDto(currentUserId: 99).ServiceEvent!.ActorUserId.Should().Be("6");
    }

    [Fact]
    public void ToDto_AGroupCallOfTheSupergroupItself_StaysTheGroups()
    {
        // Arrange
        var serviceMessage = new MessageService { id = 20, peer_id = new PeerChannel { channel_id = 600 }, action = new MessageActionGroupCall() };

        // Act & Assert
        serviceMessage.ToDto().FromId.Should().Be("600");
    }

    [Fact]
    public void ToDto_MessageServicePhoneCall_MapsCallDetails()
    {
        // Arrange
        var serviceMessage = new MessageService
        {
            id = 13,
            from_id = new PeerUser { user_id = 5 },
            peer_id = new PeerUser { user_id = 6 },
            action = new MessageActionPhoneCall
            {
                flags = MessageActionPhoneCall.Flags.video,
                duration = 44,
            },
        };

        // Act
        var dto = serviceMessage.ToDto();

        // Assert
        dto.MessageId.Should().Be("13");
        dto.Call.Type.Should().Be(DtoCallType.VideoCall);
        dto.Call.Duration.Should().Be(44);
        // A phone call is not a membership action and stays attributed so the Calls statistics keep counting it.
        dto.ServiceAction.Should().BeNull();
        dto.FromId.Should().Be("5");
    }

    [Fact]
    public void ToDto_MessageServiceChatAddUser_MapsJoinAndClearsFromId()
    {
        // Arrange
        var serviceMessage = new MessageService
        {
            id = 20,
            from_id = new PeerUser { user_id = 5 },
            peer_id = new PeerChat { chat_id = 10 },
            action = new MessageActionChatAddUser { users = [7, 8] },
        };

        // Act
        var dto = serviceMessage.ToDto();

        // Assert: a join is not authored content, so FromId is cleared (no phantom scope) and the actor is preserved.
        dto.FromId.Should().BeEmpty();
        dto.ServiceAction.Should().NotBeNull();
        dto.ServiceAction!.Type.Should().Be(DtoMembershipEventType.Joined);
        dto.ServiceAction.AffectedUserIds.Should().Equal("7", "8");
        dto.ServiceAction.ActorUserId.Should().Be("5");
    }

    [Theory]
    [InlineData(typeof(MessageActionChatJoinedByLink))]
    [InlineData(typeof(MessageActionChatJoinedByRequest))]
    [InlineData(typeof(MessageActionChatJoinedViaCommunity))]
    public void ToDto_MessageServiceOfASelfJoin_MapsSelfJoin(Type actionType)
    {
        // Arrange
        var serviceMessage = new MessageService
        {
            id = 21,
            from_id = new PeerUser { user_id = 7 },
            peer_id = new PeerChat { chat_id = 10 },
            action = (MessageAction)Activator.CreateInstance(actionType)!,
        };

        // Act
        var dto = serviceMessage.ToDto();

        // Assert: the joining user is the message author, recorded as both affected and actor.
        dto.FromId.Should().BeEmpty();
        dto.ServiceAction!.Type.Should().Be(DtoMembershipEventType.Joined);
        dto.ServiceAction.AffectedUserIds.Should().Equal("7");
        dto.ServiceAction.ActorUserId.Should().Be("7");
    }

    [Fact]
    public void ToDto_MessageServiceChatDeleteUser_MapsLeave()
    {
        // Arrange
        var serviceMessage = new MessageService
        {
            id = 22,
            from_id = new PeerUser { user_id = 5 },
            peer_id = new PeerChat { chat_id = 10 },
            action = new MessageActionChatDeleteUser { user_id = 7 },
        };

        // Act
        var dto = serviceMessage.ToDto();

        // Assert
        dto.FromId.Should().BeEmpty();
        dto.ServiceAction!.Type.Should().Be(DtoMembershipEventType.Left);
        dto.ServiceAction.AffectedUserIds.Should().Equal("7");
        dto.ServiceAction.ActorUserId.Should().Be("5");
    }

    [Fact]
    public void ToDto_MessageServiceChatEditTitle_MapsRename()
    {
        // Arrange
        var serviceMessage = new MessageService
        {
            id = 23,
            from_id = new PeerUser { user_id = 5 },
            peer_id = new PeerChat { chat_id = 10 },
            action = new MessageActionChatEditTitle { title = "New name" },
        };

        // Act
        var dto = serviceMessage.ToDto();

        // Assert
        dto.FromId.Should().BeEmpty();
        dto.ServiceAction!.Type.Should().Be(DtoMembershipEventType.TitleChanged);
        dto.ServiceAction.NewTitle.Should().Be("New name");
        dto.ServiceAction.AffectedUserIds.Should().BeEmpty();
        dto.ServiceAction.ActorUserId.Should().Be("5");
    }

    [Fact]
    public void ToDto_MessageEmpty_ReturnsNull()
    {
        // Arrange
        var empty = new MessageEmpty { id = 42 };

        // Act
        var dto = empty.ToDto();

        // Assert
        dto.Should().BeNull("MessageEmpty represents a non-existent message placeholder");
    }

    [Fact]
    public void ToDto_UnknownMessageType_DoesNotThrowAndReturnsPlaceholder()
    {
        // Telegram adds MessageBase subclasses over time; an unknown one must not crash the whole download.
        // Arrange
        var unknown = new UnknownMessageType(messageId: 7);

        // Act
        var act = () => unknown.ToDto();

        // Assert
        var dto = act.Should().NotThrow().Subject;
        dto.Should().NotBeNull();
        dto.MessageId.Should().Be("7");
    }

    private static ReactionCount ThumbsUp(int count) =>
        new() { reaction = new ReactionEmoji { emoticon = "👍" }, count = count };

    private static MessagePeerReaction Reactor(long userId, string emoji) =>
        new() { peer_id = new PeerUser { user_id = userId }, reaction = new ReactionEmoji { emoticon = emoji } };

    private sealed class UnknownMessageType(int messageId) : MessageBase
    {
        public override int ID => messageId;

        public override void WriteTL(BinaryWriter writer)
            => throw new NotSupportedException("Test stub: WriteTL is not implemented for synthetic MessageBase subclasses.");
    }
}
