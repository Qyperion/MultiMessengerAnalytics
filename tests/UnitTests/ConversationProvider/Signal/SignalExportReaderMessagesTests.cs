using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.FileImport;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Text.Json.Nodes;

using Xunit;

using static MultiMessengerAnalytics.UnitTests.ConversationProvider.Signal.SignalExport;
using static MultiMessengerAnalytics.UnitTests.TestSupport.FileImports;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Signal;

public class SignalExportReaderMessagesTests
{
    private const string Placeholder = "\uFFFC";

    private static readonly string TeamId = ExportIds.Of("Team");

    /// <summary>The messages of the chat with Alex.</summary>
    private static async Task<(ExportSummary Summary, List<DtoMessage> Messages)> ReadWithAlexAsync(Func<SignalExport, SignalExport> items)
    {
        var sink = new RecordingCorpusSink();
        var summary = await items(WithChats()).ReadAsync(sink);
        return (summary, sink.Started.SingleOrDefault(chat => chat.Id == AlexId).Messages ?? []);
    }

    private static JsonObject Mention(int start, string aci) => new() { ["start"] = start, ["length"] = 1, ["mentionAci"] = aci };

    private static JsonObject Attachment(string contentType, string? flag = null, string? fileName = null, double? seconds = null, long size = 4096)
    {
        var pointer = new JsonObject { ["contentType"] = contentType, ["locatorInfo"] = new JsonObject { ["size"] = size } };
        if (fileName is not null)
            pointer["fileName"] = fileName;

        if (seconds is { } duration)
            pointer["audioDurationSeconds"] = duration;

        var attachment = new JsonObject { ["pointer"] = pointer, ["wasDownloaded"] = true };
        if (flag is not null)
            attachment["flag"] = flag;

        return attachment;
    }

    private static JsonObject WithAttachments(params JsonObject[] attachments) => new() { ["attachments"] = new JsonArray([.. attachments]) };

    private static JsonObject QuoteOf(ulong authorId, long? targetSentMs, string body = "thanks")
    {
        var quote = new JsonObject { ["authorId"] = Number(authorId), ["text"] = Body("quoted"), ["type"] = "NORMAL" };
        if (targetSentMs is { } target)
            quote["targetSentTimestamp"] = Number(target);

        return new JsonObject { ["quote"] = quote, ["text"] = Body(body) };
    }

    [Fact]
    public async Task ReadAsync_Mentions_BecomeTheNameWithAnAt_MarkedWithWhoIsMeant_AndMoveTheFormattingAfterThem()
    {
        // Arrange
        var body = $"{Placeholder} and {Placeholder}, look at this";
        var text = Body(body, Mention(0, DariaAci), Json("""{"start":2,"length":3,"style":"BOLD"}"""), Mention(6, OwnerAci));

        // Act
        var sink = new RecordingCorpusSink();
        await WithChats().Item(GroupChat, AlexRecipient, FirstSentMs, "standardMessage", new JsonObject { ["text"] = text }).ReadAsync(sink);

        // Assert
        var message = sink.Started.Single(chat => chat.Id == TeamId).Messages.Single();
        message.Text.Should().Be($"@Daria Stone and @{Owner}, look at this");
        message.Entities.Should().BeEquivalentTo(new[]
        {
            new DtoTextEntity { Type = DtoTextEntityType.MentionName, Offset = 0, Length = "@Daria Stone".Length, UserId = DariaId },
            new DtoTextEntity { Type = DtoTextEntityType.Bold, Offset = "@Daria Stone ".Length, Length = 3 },
            new DtoTextEntity { Type = DtoTextEntityType.MentionName, Offset = "@Daria Stone and ".Length, Length = Owner.Length + 1, UserId = OwnerId },
        }, options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task ReadAsync_FormattingAroundAMention_HoldsTheWholeName()
    {
        // Arrange
        var text = Body($"hey {Placeholder}!", Json("""{"start":0,"length":6,"style":"ITALIC"}"""), Mention(4, DariaAci));

        // Act
        var sink = new RecordingCorpusSink();
        await WithChats().Item(GroupChat, AlexRecipient, FirstSentMs, "standardMessage", new JsonObject { ["text"] = text }).ReadAsync(sink);

        // Assert
        var message = sink.Started.Single(chat => chat.Id == TeamId).Messages.Single();
        message.Text.Should().Be("hey @Daria Stone!");
        message.Entities![0].Should().BeEquivalentTo(new { Type = DtoTextEntityType.Italic, Offset = 0, Length = "hey @Daria Stone!".Length });
    }

    [Fact]
    public async Task ReadAsync_Styles_AreMarkedByTheirKind_TheOneThatFormatsNothingAndOnePastTheTextLeftOut()
    {
        // Arrange
        var text = Body("see https://example.org/page",
            Json("""{"length":3,"style":"BOLD"}"""),
            Json("""{"length":3,"style":"ITALIC"}"""),
            Json("""{"start":4,"length":5,"style":"SPOILER"}"""),
            Json("""{"start":5,"length":5,"style":"STRIKETHROUGH"}"""),
            Json("""{"start":6,"length":5,"style":"MONOSPACE"}"""),
            Json("""{"start":7,"length":5,"style":"NONE"}"""),
            Json("""{"start":20,"length":50,"style":"BOLD"}"""));

        // Act
        var (_, messages) = await ReadWithAlexAsync(export => export.Item(AlexChat, AlexRecipient, FirstSentMs, "standardMessage", new JsonObject { ["text"] = text }));

        // Assert
        messages.Single().Text.Should().Be("see https://example.org/page");
        messages.Single().Entities!.Select(entity => (entity.Type, entity.Offset, entity.Length)).Should().Equal(
            (DtoTextEntityType.Bold, 0, 3),
            (DtoTextEntityType.Italic, 0, 3),
            (DtoTextEntityType.Spoiler, 4, 5),
            (DtoTextEntityType.Strikethrough, 5, 5),
            (DtoTextEntityType.Code, 6, 5));
    }

    [Fact]
    public async Task ReadAsync_Stickers_AreTheSameByTheirPackAndNumber()
    {
        // Arrange — the first number of a pack is not written, as every value left at its default.
        const string pack = "EYOjAUAllDC7xOT1QXuiTA==";
        const string otherPack = "IYOjAUAllDC7xOT1QXuiTA==";
        static JsonObject Sticker(string packId, string number = "") => Json($$$"""{"sticker":{"packId":"{{{packId}}}",{{{number}}}"emoji":"🙂"}}""");

        // Act
        var (_, messages) = await ReadWithAlexAsync(export => export
            .Item(AlexChat, AlexRecipient, FirstSentMs, "stickerMessage", Sticker(pack))
            .Item(AlexChat, AlexRecipient, FirstSentMs + 1, "stickerMessage", Sticker(pack, "\"stickerId\":3,"))
            .Item(AlexChat, SelfRecipient, FirstSentMs + 2, "stickerMessage", Sticker(pack, "\"stickerId\":3,"))
            .Item(AlexChat, SelfRecipient, FirstSentMs + 3, "stickerMessage", Sticker(otherPack, "\"stickerId\":3,"))
            .Item(AlexChat, SelfRecipient, FirstSentMs + 4, "stickerMessage", Json("""{"sticker":{"emoji":"🙂"}}""")));

        // Assert
        var stickers = messages.Select(message => message.Media).ToList();
        stickers.Take(4).Select(sticker => sticker.StickerId).Distinct().Should().HaveCount(3);
        stickers[1].StickerId.Should().Be(stickers[2].StickerId);
        stickers.Take(3).Select(sticker => sticker.StickerSetId).Distinct().Should().ContainSingle().Which.Should().NotBe(stickers[3].StickerSetId);
        stickers[4].Should().BeEquivalentTo(new { StickerId = (long?)null, StickerSetId = (long?)null, StickerAltEmoji = "🙂" });
    }

    [Fact]
    public async Task ReadAsync_TextTheExportCutShort_IsKeptAsItIs_AndCounted()
    {
        // Arrange
        var content = StandardText("the first two kilobytes");
        content["longText"] = new JsonObject { ["contentType"] = "text/x-signal-plain", ["locatorInfo"] = new JsonObject() };

        // Act
        var (summary, messages) = await ReadWithAlexAsync(export => export.Item(AlexChat, AlexRecipient, FirstSentMs, "standardMessage", content));

        // Assert
        messages.Single().Text.Should().Be("the first two kilobytes");
        summary.TruncatedTexts.Should().Be(1);
    }

    [Fact]
    public async Task ReadAsync_Attachments_KindFromTheFlagThenTheContentType_TheFirstStandingForTheMessage()
    {
        // Arrange
        var photos = WithAttachments(Attachment("image/jpeg", size: 2_000_000), Attachment("image/jpeg"), Attachment("image/jpeg"));
        photos["text"] = Body("our trip");

        // Act
        var (summary, messages) = await ReadWithAlexAsync(export => export
            .Item(AlexChat, AlexRecipient, FirstSentMs, "standardMessage", WithAttachments(Attachment("audio/aac", "VOICE_MESSAGE", seconds: 12.5)))
            .Item(AlexChat, AlexRecipient, FirstSentMs + 1, "standardMessage", WithAttachments(Attachment("video/mp4", "GIF")))
            .Item(AlexChat, AlexRecipient, FirstSentMs + 2, "standardMessage", photos)
            .Item(AlexChat, AlexRecipient, FirstSentMs + 3, "standardMessage", WithAttachments(Attachment("video/mp4")))
            .Item(AlexChat, AlexRecipient, FirstSentMs + 4, "standardMessage", WithAttachments(Attachment("audio/mpeg", seconds: 200)))
            .Item(AlexChat, AlexRecipient, FirstSentMs + 5, "standardMessage", WithAttachments(Attachment("application/pdf", fileName: "notes.pdf", size: 9000)))
            .Item(AlexChat, AlexRecipient, FirstSentMs + 6, "standardMessage", WithAttachments(Attachment("image/gif")))
            .Item(AlexChat, AlexRecipient, FirstSentMs + 7, "standardMessage", WithAttachments(Attachment("image/png", "FUTURE_FLAG"))));

        // Assert
        messages.Select(message => message.Media).Should().BeEquivalentTo(new[]
        {
            new DtoMedia { Type = DtoMediaType.VoiceMsg, Size = 4096, DurationSeconds = 12.5 },
            new DtoMedia { Type = DtoMediaType.Gif, Size = 4096 },
            new DtoMedia { Type = DtoMediaType.Photo, Size = 2_000_000 },
            new DtoMedia { Type = DtoMediaType.Video, Size = 4096 },
            new DtoMedia { Type = DtoMediaType.Audio, Size = 4096, DurationSeconds = 200 },
            new DtoMedia { Type = DtoMediaType.File, Size = 9000, FileName = "notes.pdf" },
            new DtoMedia { Type = DtoMediaType.Gif, Size = 4096 },
            new DtoMedia { Type = DtoMediaType.Photo, Size = 4096 },
        }, options => options.WithStrictOrdering());
        messages[2].Text.Should().Be("our trip");
        summary.UnknownValues.Should().Equal("attachment.flag=FUTURE_FLAG");
    }

    [Fact]
    public async Task ReadAsync_LinkPreviewWithoutAttachments_IsAWebLink_TheTextStayingTheSenders()
    {
        // Arrange
        var content = StandardText("look https://example.org/page");
        content["linkPreview"] = new JsonArray(new JsonObject { ["url"] = "https://example.org/page", ["title"] = "A page" });

        // Act
        var (_, messages) = await ReadWithAlexAsync(export => export.Item(AlexChat, AlexRecipient, FirstSentMs, "standardMessage", content));

        // Assert
        messages.Single().Should().BeEquivalentTo(new
        {
            Text = "look https://example.org/page",
            Media = new DtoMedia { Type = DtoMediaType.WebLink, Url = "https://example.org/page" },
        });
    }

    [Fact]
    public async Task ReadAsync_MessageWithNothingTheExportHolds_IsAnUnknownAttachment()
    {
        // Act
        var (summary, messages) = await ReadWithAlexAsync(export => export
            .Item(AlexChat, AlexRecipient, FirstSentMs, "standardMessage", new JsonObject())
            .Item(AlexChat, AlexRecipient, FirstSentMs + 1, "viewOnceMessage", new JsonObject())
            .Item(AlexChat, AlexRecipient, FirstSentMs + 2, "paymentNotification", new JsonObject { ["amountMob"] = "1.5" })
            .Item(AlexChat, AlexRecipient, FirstSentMs + 3, "giftBadge", new JsonObject { ["state"] = "OPENED" }));

        // Assert
        messages.Select(message => message.Media.Type).Should().Equal(Enumerable.Repeat(DtoMediaType.Other, 4));
    }

    [Fact]
    public async Task ReadAsync_MessageItsAuthorDeletedForEveryone_StaysAsWhoDeletedItAndWhen_AnAdminsDeletionIsLeftOut()
    {
        // Act
        var sink = new RecordingCorpusSink();
        var summary = await WithChats()
            .Text(GroupChat, AlexRecipient, FirstSentMs, "kept")
            .Item(GroupChat, AlexRecipient, FirstSentMs + 1, "remoteDeletedMessage", new JsonObject())
            .Item(GroupChat, DariaRecipient, FirstSentMs + 2, "adminDeletedMessage", new JsonObject { ["adminId"] = Number(SelfRecipient) })
            .ReadAsync(sink);

        // Assert
        var messages = sink.Started.Single().Messages;
        messages.Select(message => message.MessageId).Should().Equal(IdAt(FirstSentMs), IdAt(FirstSentMs + 1));
        messages[1].Should().BeEquivalentTo(
            new
            {
                FromId = string.Empty,
                Text = string.Empty,
                Date = DateTimeOffset.FromUnixTimeMilliseconds(FirstSentMs + 1).UtcDateTime,
                ServiceEvent = new { Kind = DtoServiceEventKind.MessageUnsent, ActorUserId = AlexId },
            },
            options => options.ExcludingMissingMembers());
        summary.Should().BeEquivalentTo(new { UnsentMessages = 1, AdminDeletedMessages = 1 }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task ReadAsync_DeletedMessageBeforeAChatsFirstMessage_WaitsForIt_AndAloneMakesNoChat()
    {
        // Act
        var sink = new RecordingCorpusSink();
        var summary = await WithChats()
            .Item(GroupChat, AlexRecipient, FirstSentMs, "remoteDeletedMessage", new JsonObject())
            .Text(GroupChat, DariaRecipient, FirstSentMs + 1, "first")
            .Item(AlexChat, AlexRecipient, FirstSentMs + 2, "remoteDeletedMessage", new JsonObject())
            .ReadAsync(sink);

        // Assert
        var (_, id, messages) = sink.Started.Should().ContainSingle().Subject;
        id.Should().Be(TeamId);
        messages.Select(message => message.MessageId).Should().Equal(IdAt(FirstSentMs), IdAt(FirstSentMs + 1));
        messages[0].ServiceEvent!.Kind.Should().Be(DtoServiceEventKind.MessageUnsent);
        summary.Should().BeEquivalentTo(new { UnsentMessages = 1, EmptyChats = 2 }, options => options.ExcludingMissingMembers());
    }

    [Fact]
    public async Task ReadAsync_OtherKindsOfMessage_AsTheOtherProvidersFillThem()
    {
        // Arrange
        var sticker = Json("""{"sticker":{"packId":"EYOjAUAllDC7xOT1QXuiTA==","stickerId":3,"emoji":"🙂","data":{"contentType":"image/webp","locatorInfo":{"size":4096}}}}""");
        var contact = Json("""{"contact":{"name":{"givenName":"Zlata"},"number":[{"value":"+380500000000","type":"MOBILE"}]}}""");
        var poll = Json("""{"question":"Where shall we go?","options":[{"option":"lake","votes":[{"voterId":"10","voteCount":1}]}]}""");

        // Act
        var (_, messages) = await ReadWithAlexAsync(export => export
            .Item(AlexChat, AlexRecipient, FirstSentMs, "stickerMessage", sticker)
            .Item(AlexChat, AlexRecipient, FirstSentMs + 1, "contactMessage", contact)
            .Item(AlexChat, AlexRecipient, FirstSentMs + 2, "poll", poll)
            .Item(AlexChat, AlexRecipient, FirstSentMs + 3, "directStoryReplyMessage", Json("""{"textReply":{"text":{"body":"nice view"}}}"""))
            .Item(AlexChat, AlexRecipient, FirstSentMs + 4, "directStoryReplyMessage", Json("""{"emoji":"🔥"}"""))
            .Text(AlexChat, AlexRecipient, FirstSentMs + 5, "an old SMS", new JsonObject { ["sms"] = true }));

        // Assert
        messages.Select(message => (message.Media.Type, message.Text)).Should().Equal(
            (DtoMediaType.Sticker, string.Empty),
            (DtoMediaType.Contact, string.Empty),
            (DtoMediaType.Poll, "Where shall we go?"),
            (DtoMediaType.None, "nice view"),
            (DtoMediaType.None, "🔥"),
            (DtoMediaType.None, "an old SMS"));
        messages[0].Media.Should().BeEquivalentTo(new { StickerAltEmoji = "🙂", Size = 4096L });
        messages.Should().OnlyContain(message => message.FromId == AlexId && message.ReactorsFetched && message.GroupedId == string.Empty);
    }

    [Fact]
    public async Task ReadAsync_Quote_LinksTheMessageOfItsAuthorAndFirstSendingTime()
    {
        // Arrange
        var edited = new JsonObject
        {
            ["revisions"] = new JsonArray(Revision(AlexChat, SelfRecipient, FirstSentMs + 1, "frist")),
        };

        // Act
        var (summary, messages) = await ReadWithAlexAsync(export => export
            .Text(AlexChat, AlexRecipient, FirstSentMs, "one")
            .Text(AlexChat, SelfRecipient, FirstSentMs, "two")
            .Text(AlexChat, SelfRecipient, FirstSentMs + 60_000, "first", edited)
            .Item(AlexChat, AlexRecipient, FirstSentMs + 70_000, "standardMessage", QuoteOf(SelfRecipient, FirstSentMs))
            .Item(AlexChat, AlexRecipient, FirstSentMs + 70_001, "standardMessage", QuoteOf(SelfRecipient, FirstSentMs + 1))
            .Item(AlexChat, AlexRecipient, FirstSentMs + 70_002, "standardMessage", QuoteOf(AlexRecipient, FirstSentMs + 1))
            .Item(AlexChat, AlexRecipient, FirstSentMs + 70_003, "standardMessage", QuoteOf(SelfRecipient, targetSentMs: null)));

        // Assert
        messages.Skip(3).Select(message => message.ReplyToMessageId).Should().Equal(IdAt(FirstSentMs, 1), IdAt(FirstSentMs + 1), null, null);
        summary.UnlinkedReplies.Should().Be(2);
    }

    [Fact]
    public async Task ReadAsync_QuoteOfAMessageThatCameLate_LinksItsShiftedId()
    {
        // Act
        var (summary, messages) = await ReadWithAlexAsync(export => export
            .Text(AlexChat, AlexRecipient, FirstSentMs + 5000, "later")
            .Text(AlexChat, SelfRecipient, FirstSentMs, "late")
            .Item(AlexChat, AlexRecipient, FirstSentMs + 9000, "standardMessage", QuoteOf(SelfRecipient, FirstSentMs)));

        // Assert
        messages[^1].ReplyToMessageId.Should().Be(IdAt(FirstSentMs + 5000, 1));
        summary.UnlinkedReplies.Should().Be(0);
    }

    [Fact]
    public async Task ReadAsync_MessageOfASenderWhoseClockRunsAhead_IsDatedNoLaterThanTheExport_AndAQuoteStillFindsIt()
    {
        // Arrange
        const long aheadMs = ExportedMs + (400L * 24 * 60 * 60 * 1000);

        // Act
        var (summary, messages) = await ReadWithAlexAsync(export => export
            .Text(AlexChat, AlexRecipient, aheadMs, "from tomorrow")
            .Item(AlexChat, SelfRecipient, FirstSentMs, "standardMessage", QuoteOf(AlexRecipient, aheadMs)));

        // Assert
        var exportedAt = DateTimeOffset.FromUnixTimeMilliseconds(ExportedMs).UtcDateTime;
        messages.Select(message => (message.MessageId, message.Date)).Should().Equal(
            (IdAt(ExportedMs), exportedAt), (IdAt(ExportedMs, 1), DateTimeOffset.FromUnixTimeMilliseconds(FirstSentMs).UtcDateTime));
        messages[1].ReplyToMessageId.Should().Be(IdAt(ExportedMs));
        summary.LatestMessageDate.Should().Be(exportedAt);
    }

    [Fact]
    public async Task ReadAsync_Reactions_OnePerEmojiWhetherItCarriesThePresentationSelector_WithWhoLeftThem()
    {
        // Arrange
        var content = StandardText("hi");
        content["reactions"] = new JsonArray(
            Reaction("❤", SelfRecipient, FirstSentMs + 1),
            Reaction("❤\uFE0F", DariaRecipient, FirstSentMs + 2),
            Reaction("😮", SelfRecipient, FirstSentMs + 3));

        // Act
        var sink = new RecordingCorpusSink();
        await WithChats().Item(GroupChat, AlexRecipient, FirstSentMs, "standardMessage", content).ReadAsync(sink);

        // Assert
        sink.Started.Single().Messages.Single().Reactions.Should().BeEquivalentTo(new[]
        {
            new DtoReaction { Emoji = "❤", Count = 2, ReactorUserIds = [OwnerId, DariaId] },
            new DtoReaction { Emoji = "😮", Count = 1, ReactorUserIds = [OwnerId] },
        });
    }

    [Fact]
    public async Task ReadAsync_EditedMessage_DatedWhenFirstSent_EditedWhenLastChanged_WithTheLastText()
    {
        // Arrange
        var revisions = new JsonObject
        {
            ["revisions"] = new JsonArray(
                Revision(AlexChat, AlexRecipient, FirstSentMs, "frist"),
                Revision(AlexChat, AlexRecipient, FirstSentMs + 30_000, "firts")),
        };

        // Act
        var (_, messages) = await ReadWithAlexAsync(export => export.Text(AlexChat, AlexRecipient, FirstSentMs + 60_000, "first", revisions));

        // Assert
        messages.Single().Should().BeEquivalentTo(new
        {
            MessageId = IdAt(FirstSentMs),
            Date = At(FirstSentMs),
            EditDate = (DateTime?)At(FirstSentMs + 60_000),
            Text = "first",
        });
    }

    [Fact]
    public async Task ReadAsync_MessageSentBetweenAnEditsFirstSendingAndItsLastChange_IsNotLate()
    {
        // Arrange
        var revisions = new JsonObject { ["revisions"] = new JsonArray(Revision(AlexChat, SelfRecipient, FirstSentMs, "frist")) };

        // Act
        var (summary, messages) = await ReadWithAlexAsync(export => export
            .Text(AlexChat, SelfRecipient, FirstSentMs + 20_000, "first", revisions)
            .Text(AlexChat, SelfRecipient, FirstSentMs + 9000, "second"));

        // Assert
        messages.Select(message => message.MessageId).Should().Equal(IdAt(FirstSentMs), IdAt(FirstSentMs + 9000));
    }

    [Fact]
    public async Task ReadAsync_PinnedMessage_IsPinned()
    {
        // Act
        var (_, messages) = await ReadWithAlexAsync(export => export
            .Text(AlexChat, AlexRecipient, FirstSentMs, "pin me", new JsonObject { ["pinDetails"] = Json("""{"pinnedAtTimestamp":"1700000009000","pinNeverExpires":true}""") })
            .Text(AlexChat, AlexRecipient, FirstSentMs + 1, "not me"));

        // Assert
        messages.Select(message => message.IsPinned).Should().Equal(true, false);
    }

    [Fact]
    public async Task ReadAsync_AuthorTheFileDoesNotList_IsStillSomeone()
    {
        // Act
        var (summary, messages) = await ReadWithAlexAsync(export => export
            .Text(AlexChat, 99, FirstSentMs, "who am I")
            .Text(AlexChat, 99, FirstSentMs + 1, "still me"));

        // Assert
        messages.Select(message => message.FromId).Should().Equal(Enumerable.Repeat(ExportIds.Of("recipient:99"), 2));
    }
}
