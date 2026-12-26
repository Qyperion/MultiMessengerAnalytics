using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Services.Export;
using MultiMessengerAnalytics.Application.Services.Export.Models;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;

using System.Text.Json;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services.Export;

public class ExportServiceTests
{
    [Fact]
    public async Task WriteMessagesJsonAsync_SerializesExpectedDialogUsersAndMessages()
    {
        // Arrange
        var service = new ExportService();
        var messages = new[]
        {
            new Message
            {
                MessageId = "message-1",
                FromId = "user-1",
                Date = new DateTime(2026, 5, 13, 12, 0, 0, DateTimeKind.Utc),
                Text = "hello",
                IsForwarded = true,
                Media = new Media { Type = MediaType.Photo, Size = 42 },
                Call = new Call { Type = CallType.AudioCall, Duration = 60 },
            },
        };
        var users = new[] { new User { Id = "user-1", FirstName = "Ada", LastName = "Lovelace" } };

        // Act
        var root = await SerializeAsync(service, "dialog-1", "Dialog", messages, users);

        // Assert
        root.GetProperty("dialogId").GetString().Should().Be("dialog-1");
        root.GetProperty("dialogName").GetString().Should().Be("Dialog");
        root.GetProperty("totalMessages").GetInt32().Should().Be(1);
        root.GetProperty("users")[0].GetProperty("firstName").GetString().Should().Be("Ada");
        root.GetProperty("messages")[0].GetProperty("mediaType").GetString().Should().Be("Photo");
        root.GetProperty("messages")[0].GetProperty("callDuration").GetInt32().Should().Be(60);
    }

    [Fact]
    public async Task WriteMessagesJsonAsync_DoesNotSerializeFieldsOutsideExportContract()
    {
        // Arrange
        var service = new ExportService();
        var messages = new[] { new Message { MessageId = "message-1", FromId = "user-1", Date = DateTime.UtcNow, Text = "safe" } };
        var users = new[] { new User { Id = "user-1", FirstName = "Ada", LastName = "Lovelace" } };

        // Act
        var root = await SerializeAsync(service, "dialog-1", "Dialog", messages, users);

        // Assert
        root.EnumerateObject().Select(x => x.Name).Should().BeEquivalentTo(
            ["dialogId", "dialogName", "exportedAt", "timeZone", "totalMessages", "users", "messages"]);
        root.GetProperty("users")[0].EnumerateObject().Select(x => x.Name).Should().BeEquivalentTo(
            ["id", "firstName", "lastName"]);
        root.GetProperty("messages")[0].EnumerateObject().Select(x => x.Name).Should().BeEquivalentTo(
            ["messageId", "fromId", "date", "text", "isForwarded", "mediaType"]);
    }

    [Fact]
    public async Task WriteMessagesJsonAsync_ExportsReactionsWithReactorUserIds()
    {
        // Arrange
        var service = new ExportService();
        var messages = new[]
        {
            new Message
            {
                MessageId = "message-1",
                FromId = "user-1",
                Date = new DateTime(2026, 5, 13, 12, 0, 0, DateTimeKind.Utc),
                Text = "hi",
                Reactions = [new Reaction { Emoji = "👍", Count = 2, ReactorUserIds = ["7", "8"] }],
            },
        };
        var users = new[] { new User { Id = "user-1", FirstName = "Ada", LastName = "Lovelace" } };

        // Act
        var root = await SerializeAsync(service, "dialog-1", "Dialog", messages, users);

        // Assert
        var reaction = root.GetProperty("messages")[0].GetProperty("reactions")[0];
        reaction.GetProperty("emoji").GetString().Should().Be("👍");
        reaction.GetProperty("count").GetInt32().Should().Be(2);
        reaction.GetProperty("reactorUserIds").EnumerateArray().Select(x => x.GetString()).Should().Equal("7", "8");
    }

    [Fact]
    public async Task WriteMessagesJsonAsync_ReactionWithoutReactorIds_OmitsReactorUserIds()
    {
        // Arrange
        var service = new ExportService();
        var messages = new[]
        {
            new Message
            {
                MessageId = "message-1",
                FromId = "user-1",
                Date = new DateTime(2026, 5, 13, 12, 0, 0, DateTimeKind.Utc),
                Text = "hi",
                Reactions = [new Reaction { Emoji = "👍", Count = 2 }],
            },
        };
        var users = new[] { new User { Id = "user-1", FirstName = "Ada", LastName = "Lovelace" } };

        // Act
        var root = await SerializeAsync(service, "dialog-1", "Dialog", messages, users);

        // Assert — an unattributed reaction omits the reactor list entirely rather than emitting an empty array.
        var reaction = root.GetProperty("messages")[0].GetProperty("reactions")[0];
        reaction.TryGetProperty("reactorUserIds", out _).Should().BeFalse();
    }

    [Fact]
    public async Task WriteMessagesJsonAsync_ExportsEnrichmentFieldsWhenPresent()
    {
        // Arrange
        var service = new ExportService();
        var messages = new[]
        {
            new Message
            {
                MessageId = "message-1",
                FromId = "user-1",
                Date = new DateTime(2026, 5, 13, 12, 0, 0, DateTimeKind.Utc),
                Text = "@ada",
                IsForwarded = true,
                Media = new Media { Type = MediaType.Video, Size = 42, DurationSeconds = 12.5, FileName = "clip.mp4", Url = "https://example.invalid" },
                Call = new Call { Type = CallType.AudioCall, Duration = 60, DiscardReason = CallDiscardReason.Hangup },
                ForwardInfo = new ForwardInfo
                {
                    SourceUserId = "42",
                    SourceName = "Ada Lovelace",
                    OriginalDate = new DateTime(2026, 5, 12, 8, 0, 0, DateTimeKind.Utc),
                },
                Entities = [new TextEntity { Type = TextEntityType.MentionName, Offset = 0, Length = 4, UserId = "42" }],
                ViaBotId = "99",
                GroupedId = "777",
                IsPinned = true,
            },
        };
        var users = new[] { new User { Id = "user-1", FirstName = "Ada", LastName = "Lovelace" } };

        // Act
        var root = await SerializeAsync(service, "dialog-1", "Dialog", messages, users);

        // Assert
        var message = root.GetProperty("messages")[0];
        message.GetProperty("mediaDurationSeconds").GetDouble().Should().Be(12.5);
        message.GetProperty("mediaFileName").GetString().Should().Be("clip.mp4");
        message.GetProperty("mediaUrl").GetString().Should().Be("https://example.invalid");
        message.GetProperty("callDiscardReason").GetString().Should().Be("Hangup");
        message.GetProperty("forward").GetProperty("sourceUserId").GetString().Should().Be("42");
        message.GetProperty("forward").GetProperty("sourceName").GetString().Should().Be("Ada Lovelace");
        message.GetProperty("viaBotId").GetString().Should().Be("99");
        message.GetProperty("groupedId").GetString().Should().Be("777");
        message.GetProperty("isPinned").GetBoolean().Should().BeTrue();
        var entity = message.GetProperty("entities")[0];
        entity.GetProperty("type").GetString().Should().Be("MentionName");
        entity.GetProperty("offset").GetInt32().Should().Be(0);
        entity.GetProperty("length").GetInt32().Should().Be(4);
        entity.GetProperty("userId").GetString().Should().Be("42");
    }

    [Fact]
    public async Task WriteMessagesJsonAsync_ExportsWhatAMessageAnswers_WhenItWasEdited_AndTheBotsName()
    {
        // Arrange
        var messages = new[]
        {
            new Message
            {
                MessageId = "message-2",
                FromId = "user-1",
                Date = new DateTime(2026, 5, 13, 12, 0, 0),
                Text = "yes",
                ReplyToMessageId = "message-1",
                EditDate = new DateTime(2026, 5, 13, 12, 5, 0),
                ViaBotId = "99",
                ViaBotName = "@gif",
            },
        };

        // Act
        var root = await SerializeAsync(new ExportService(), "dialog-1", "Dialog", messages, []);

        // Assert
        var message = root.GetProperty("messages")[0];
        message.GetProperty("replyToMessageId").GetString().Should().Be("message-1");
        message.GetProperty("editDate").GetString().Should().Be("2026-05-13T12:05:00");
        message.GetProperty("viaBotName").GetString().Should().Be("@gif");
        message.TryGetProperty("serviceEvent", out _).Should().BeFalse();
    }

    [Fact]
    public async Task WriteMessagesJsonAsync_ExportsWhatAServiceLineTells()
    {
        // Arrange
        var date = new DateTime(2026, 5, 13, 12, 0, 0);
        var messages = new[]
        {
            new Message
            {
                MessageId = "joined",
                Date = date,
                ServiceAction = new MessageServiceAction { Type = MembershipEventType.Joined, ActorUserId = "1", AffectedUserIds = ["2", "3"] },
            },
            new Message
            {
                MessageId = "renamed",
                Date = date,
                ServiceAction = new MessageServiceAction { Type = MembershipEventType.TitleChanged, ActorUserId = "1", NewTitle = "Hikers" },
            },
            new Message
            {
                MessageId = "pinned",
                Date = date,
                ServiceEvent = new MessageServiceEvent { Kind = ServiceEventKind.Pinned, ActorUserId = "1", TargetMessageId = "joined" },
            },
            new Message
            {
                MessageId = "timer",
                Date = date,
                ServiceEvent = new MessageServiceEvent { Kind = ServiceEventKind.AutoDeleteTimerChanged, Value = "86400" },
            },
        };

        // Act
        var root = await SerializeAsync(new ExportService(), "dialog-1", "Dialog", messages, []);

        // Assert
        var events = root.GetProperty("messages").EnumerateArray().Select(message => message.GetProperty("serviceEvent").GetRawText());
        events.Select(json => JsonSerializer.Serialize(JsonDocument.Parse(json))).Should().Equal(
            """{"kind":"Joined","actorUserId":"1","affectedUserIds":["2","3"]}""",
            """{"kind":"TitleChanged","actorUserId":"1","newTitle":"Hikers"}""",
            """{"kind":"Pinned","actorUserId":"1","targetMessageId":"joined"}""",
            """{"kind":"AutoDeleteTimerChanged","value":"86400"}""");
    }

    [Fact]
    public async Task WriteMessagesJsonAsync_ExportsWhatIsInsideAPollAStickerADieAndAFile()
    {
        // Arrange
        var date = new DateTime(2026, 5, 13, 12, 0, 0);
        Media[] media =
        [
            new()
            {
                Type = MediaType.Poll,
                Poll = new Poll
                {
                    Question = "Where do we meet?",
                    IsMultipleChoice = true,
                    TotalVoters = 5,
                    Options = [new PollOption { Text = "At the lake", Voters = 3, IsChosen = true }, new PollOption { Text = "In the park", Voters = 2 }],
                },
            },
            new() { Type = MediaType.Poll, Poll = new Poll { Question = "Votes kept back", Options = [new PollOption { Text = "Yes" }] } },
            new() { Type = MediaType.Sticker, StickerAltEmoji = "😺", StickerId = 7, StickerSetId = 1_234_567_890_123_456_789, StickerSetAccessHash = 42, Size = 20_000 },
            new() { Type = MediaType.Dice, DiceEmoji = "🎯", DiceValue = 6 },
            new() { Type = MediaType.File, FileName = "plan.pdf", Size = 3_000_000_000 },
        ];
        var messages = media.Select((attachment, index) => new Message { MessageId = $"{index}", FromId = "1", Date = date, Media = attachment }).ToArray();

        // Act
        var root = await SerializeAsync(new ExportService(), "dialog-1", "Dialog", messages, []);

        // Assert
        string[] shared = ["messageId", "fromId", "date", "text", "isForwarded"];
        var attachments = root.GetProperty("messages").EnumerateArray().Select(message => JsonSerializer.Serialize(
            message.EnumerateObject().Where(field => !shared.Contains(field.Name)).ToDictionary(field => field.Name, field => field.Value)));
        string[] expected =
        [
            """{"mediaType":"Poll","poll":{"question":"Where do we meet?","isClosed":false,"isQuiz":false,"isMultipleChoice":true,"totalVoters":5,"options":[{"text":"At the lake","voters":3,"isChosen":true},{"text":"In the park","voters":2,"isChosen":false}]}}""",
            """{"mediaType":"Poll","poll":{"question":"Votes kept back","isClosed":false,"isQuiz":false,"isMultipleChoice":false,"options":[{"text":"Yes","isChosen":false}]}}""",
            """{"mediaType":"Sticker","mediaSizeBytes":20000,"stickerEmoji":"😺","stickerSetId":"1234567890123456789"}""",
            """{"mediaType":"Dice","diceEmoji":"🎯","diceValue":6}""",
            """{"mediaType":"File","mediaFileName":"plan.pdf","mediaSizeBytes":3000000000}""",
        ];
        attachments.Should().Equal(expected.Select(json => JsonSerializer.Serialize(JsonDocument.Parse(json))));
    }

    [Fact]
    public async Task WriteMessagesJsonAsync_NamesTheZonesTheDatesAreWrittenIn()
    {
        // Arrange
        var home = TimeZoneInfo.FindSystemTimeZoneById("Europe/Kyiv");
        var away = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");
        var zones = new ZoneTimeline(home, [new ZonePeriod(new DateOnly(2025, 3, 1), new DateOnly(2025, 3, 20), away)]);

        // Act
        var root = await SerializeAsync(new ExportService(), "dialog-1", "Dialog", [], [], zones);

        // Assert
        root.GetProperty("timeZone").GetString().Should().Be(home.Id);
        var period = root.GetProperty("timeZonePeriods").EnumerateArray().Should().ContainSingle().Subject;
        period.GetProperty("firstDay").GetString().Should().Be("2025-03-01");
        period.GetProperty("lastDay").GetString().Should().Be("2025-03-20");
        period.GetProperty("timeZone").GetString().Should().Be(away.Id);
    }

    [Fact]
    public async Task WriteMessagesJsonAsync_ACallWithoutALength_KeepsItsKind_AndLeavesTheLengthOut()
    {
        // Arrange
        var service = new ExportService();
        var messages = new[]
        {
            new Message
            {
                MessageId = "message-1",
                FromId = "user-1",
                Date = new DateTime(2026, 5, 13, 12, 0, 0, DateTimeKind.Utc),
                Call = new Call { Type = CallType.VideoCall, DiscardReason = CallDiscardReason.Missed },
            },
        };
        var users = new[] { new User { Id = "user-1", FirstName = "Ada", LastName = "Lovelace" } };

        // Act
        var root = await SerializeAsync(service, "dialog-1", "Dialog", messages, users);

        // Assert
        var message = root.GetProperty("messages")[0];
        message.GetProperty("callType").GetString().Should().Be("VideoCall");
        message.TryGetProperty("callDuration", out _).Should().BeFalse();
    }

    [Fact]
    public async Task WriteMessagesJsonAsync_AnImportedMessageSentViaABot_KeepsTheBotsUsernameInViaBotId()
    {
        // Arrange
        var service = new ExportService();
        var messages = new[]
        {
            new Message
            {
                MessageId = "message-1",
                FromId = "user-1",
                Date = new DateTime(2026, 5, 13, 12, 0, 0, DateTimeKind.Utc),
                Media = new Media { Type = MediaType.Gif },
                ViaBotId = "gif",
            },
        };
        var users = new[] { new User { Id = "user-1", FirstName = "Ada", LastName = "Lovelace" } };

        // Act
        var root = await SerializeAsync(service, "dialog-1", "Dialog", messages, users);

        // Assert
        root.GetProperty("messages")[0].GetProperty("viaBotId").GetString().Should().Be("gif");
    }

    [Fact]
    public async Task WriteMessagesJsonAsync_ForwardWithoutAnOriginalDate_LeavesTheDateOut()
    {
        // Arrange
        var service = new ExportService();
        var messages = new[]
        {
            new Message
            {
                MessageId = "message-1",
                FromId = "user-1",
                Date = new DateTime(2026, 5, 13, 12, 0, 0, DateTimeKind.Utc),
                Text = "look",
                IsForwarded = true,
                ForwardInfo = new ForwardInfo { SourceName = "News" },
            },
        };
        var users = new[] { new User { Id = "user-1", FirstName = "Ada", LastName = "Lovelace" } };

        // Act
        var root = await SerializeAsync(service, "dialog-1", "Dialog", messages, users);

        // Assert
        root.GetProperty("messages")[0].GetProperty("forward").EnumerateObject().Select(x => x.Name).Should()
            .BeEquivalentTo(["sourceName"]);
    }

    [Fact]
    public async Task WriteMessagesJsonAsync_OmitsEnrichmentFieldsAtDefaults()
    {
        // Arrange — a message without enrichment data.
        var service = new ExportService();
        var messages = new[]
        {
            new Message
            {
                MessageId = "message-1",
                FromId = "user-1",
                Date = new DateTime(2026, 5, 13, 12, 0, 0, DateTimeKind.Utc),
                Text = "plain",
                Media = new Media { Type = MediaType.Photo },
                Call = new Call { Type = CallType.AudioCall, Duration = 60 },
            },
        };
        var users = new[] { new User { Id = "user-1", FirstName = "Ada", LastName = "Lovelace" } };

        // Act
        var root = await SerializeAsync(service, "dialog-1", "Dialog", messages, users);

        // Assert
        root.GetProperty("messages")[0].EnumerateObject().Select(x => x.Name).Should().BeEquivalentTo(
            ["messageId", "fromId", "date", "text", "isForwarded", "mediaType", "callType", "callDuration"]);
    }

    [Fact]
    public async Task WriteMessagesJsonAsync_ExportsChannelCountersWhenPresent()
    {
        // Arrange
        var service = new ExportService();
        var messages = new[]
        {
            new Message
            {
                MessageId = "post-1",
                FromId = "channel-1",
                Date = new DateTime(2026, 5, 13, 12, 0, 0, DateTimeKind.Utc),
                Text = "Breaking",
                Views = 10000,
                ForwardsCount = 25,
                CommentsCount = 42,
                PostAuthor = "Editor",
                IsPost = true,
            },
        };

        // Act
        var root = await SerializeAsync(service, "channel-1", "News", messages, []);

        // Assert
        var message = root.GetProperty("messages")[0];
        message.GetProperty("views").GetInt32().Should().Be(10000);
        message.GetProperty("forwardsCount").GetInt32().Should().Be(25);
        message.GetProperty("commentsCount").GetInt32().Should().Be(42);
        message.GetProperty("postAuthor").GetString().Should().Be("Editor");
        message.GetProperty("isPost").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task WriteMessagesJsonAsync_ChannelCounters_RoundTripThroughExportedMessage()
    {
        // Arrange
        var service = new ExportService();
        var messages = new[]
        {
            new Message
            {
                MessageId = "post-1",
                Date = new DateTime(2026, 5, 13, 12, 0, 0, DateTimeKind.Utc),
                Views = 999,
                ForwardsCount = 7,
                CommentsCount = 3,
                PostAuthor = "Editor",
                IsPost = true,
            },
        };

        // Act
        using var stream = new MemoryStream();
        await service.WriteMessagesJsonAsync(stream, "channel-1", "News", messages, [], ZoneTimeline.Utc, TestContext.Current.CancellationToken);
        stream.Position = 0;
        var exported = await JsonSerializer.DeserializeAsync<ExportedDialog>(
            stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, TestContext.Current.CancellationToken);

        // Assert
        var message = exported!.Messages.Should().ContainSingle().Subject;
        message.Views.Should().Be(999);
        message.ForwardsCount.Should().Be(7);
        message.CommentsCount.Should().Be(3);
        message.PostAuthor.Should().Be("Editor");
        message.IsPost.Should().BeTrue();
    }

    [Fact]
    public void ExportedMessage_JsonWithoutChannelFields_DeserializesToDefaults()
    {
        // Arrange — a JSON export without the channel fields.
        const string json = """
            { "messages": [ { "messageId": "m1", "fromId": "u1", "text": "hi" } ] }
            """;

        // Act
        var exported = JsonSerializer.Deserialize<ExportedDialog>(
            json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        // Assert — absent channel fields fall to their defaults.
        var message = exported!.Messages.Should().ContainSingle().Subject;
        message.Views.Should().BeNull();
        message.ForwardsCount.Should().BeNull();
        message.CommentsCount.Should().BeNull();
        message.PostAuthor.Should().BeNull();
        message.IsPost.Should().BeNull();
    }

    private static async Task<JsonElement> SerializeAsync(
        ExportService service,
        string dialogId,
        string dialogName,
        IReadOnlyCollection<Message> messages,
        IReadOnlyCollection<User> users,
        ZoneTimeline? zones = null)
    {
        using var stream = new MemoryStream();
        await service.WriteMessagesJsonAsync(stream, dialogId, dialogName, messages, users, zones ?? ZoneTimeline.Utc, TestContext.Current.CancellationToken);
        stream.Position = 0;
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: TestContext.Current.CancellationToken);
        return document.RootElement.Clone();
    }
}
