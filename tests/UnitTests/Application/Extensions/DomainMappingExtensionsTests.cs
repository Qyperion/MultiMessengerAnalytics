using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Extensions;

public class DomainMappingExtensionsTests
{
    [Fact]
    public void ToDomain_WithDtoUser_PreservesIdentityFields()
    {
        // Arrange
        var dto = new DtoUser { Id = "user-1", FirstName = "Ada", LastName = "Lovelace" };

        // Act
        var result = dto.ToDomain();

        // Assert
        result.Should().BeEquivalentTo(new User { Id = "user-1", FirstName = "Ada", LastName = "Lovelace" });
    }

    [Fact]
    public void ToDomain_WithDtoUser_CarriesTheBotFlag()
    {
        // Act & Assert
        new DtoUser { Id = "bot-1", FirstName = "Botty", IsBot = true }.ToDomain().IsBot.Should().BeTrue();
        new DtoUser { Id = "user-1", FirstName = "Ada" }.ToDomain().IsBot.Should().BeFalse();
    }

    [Fact]
    public void ToDomain_WithDtoChatParticipant_ProjectsJoinDateIntoTheDisplayZone()
    {
        // Arrange
        var timeZone = TestTimeZones.Fixed(TimeSpan.FromHours(3));
        var dto = new DtoChatParticipant
        {
            UserId = "7",
            InviterUserId = "1",
            JoinedDate = new DateTime(2026, 2, 1, 12, 0, 0, DateTimeKind.Utc),
            Rank = DtoChatParticipantRank.Admin,
        };

        // Act
        var member = dto.ToDomain(new ZoneTimeline(timeZone));

        // Assert
        member.Should().Be(new ChatMember("7", new DateTime(2026, 2, 1, 15, 0, 0), "1", ChatMemberRank.Admin));
    }

    [Fact]
    public void ToDomain_WithDatelessCreatorParticipant_KeepsNulls()
    {
        // Arrange & Act
        var dto = new DtoChatParticipant { UserId = "1", Rank = DtoChatParticipantRank.Creator };

        // Assert
        dto.ToDomain(new ZoneTimeline(TimeZoneInfo.Utc)).Should().Be(new ChatMember("1", null, null, ChatMemberRank.Creator));
    }

    [Fact]
    public void ToDomain_WithDtoMessage_PreservesMessageFieldsAndNestedValues()
    {
        // Arrange
        var date = new DateTime(2026, 5, 13, 10, 0, 0, DateTimeKind.Utc);
        var editDate = date.AddMinutes(5);
        var dto = new DtoMessage
        {
            MessageId = "message-1",
            FromId = "user-1",
            Date = date,
            Text = "hello",
            ForwardInfo = new DtoForwardInfo { SourceName = "Ada" },
            ReplyToMessageId = "reply-1",
            EditDate = editDate,
            Media = new DtoMedia { Type = DtoMediaType.Video, Size = 2048, FileName = "clip.mp4", Url = "https://example.invalid/clip" },
            Call = new DtoCall { Type = DtoCallType.VideoCall, Duration = 120 },
            Reactions = [new DtoReaction { Emoji = "ok", Count = 3, IsCustomEmoji = true }],
        };

        // Act
        var result = dto.ToDomain(new ZoneTimeline(TimeZoneInfo.Utc));

        // Assert
        result.MessageId.Should().Be("message-1");
        result.FromId.Should().Be("user-1");
        result.Date.Should().Be(date);
        result.Text.Should().Be("hello");
        result.IsForwarded.Should().BeTrue();
        result.ReplyToMessageId.Should().Be("reply-1");
        result.EditDate.Should().Be(editDate);
        result.Media.Should().BeEquivalentTo(new Media { Type = MediaType.Video, Size = 2048, FileName = "clip.mp4", Url = "https://example.invalid/clip" });
        result.Call.Should().BeEquivalentTo(new Call { Type = CallType.VideoCall, Duration = 120 });
        result.Reactions.Should().ContainSingle().Which.Should().BeEquivalentTo(new Reaction { Emoji = "ok", Count = 3, IsCustomEmoji = true });
    }

    [Fact]
    public void ToDomain_WithDtoMessage_MapsEnrichmentFieldsAndProjectsForwardDate()
    {
        // Arrange
        var timeZone = TestTimeZones.Fixed(TimeSpan.FromHours(3));
        var dto = new DtoMessage
        {
            MessageId = "message-1",
            Date = new DateTime(2026, 5, 13, 10, 0, 0, DateTimeKind.Utc),
            Media = new DtoMedia(),
            ForwardInfo = new DtoForwardInfo
            {
                SourceUserId = "42",
                SourceName = "Ada Lovelace",
                OriginalDate = new DateTime(2026, 5, 12, 23, 30, 0, DateTimeKind.Utc),
            },
            Entities =
            [
                new DtoTextEntity { Type = DtoTextEntityType.MentionName, Offset = 0, Length = 5, UserId = "42" },
                new DtoTextEntity { Type = DtoTextEntityType.TextUrl, Offset = 6, Length = 4, Url = "https://example.invalid" },
            ],
            ViaBotId = "99",
            GroupedId = "777",
            IsPinned = true,
        };

        // Act
        var result = dto.ToDomain(new ZoneTimeline(timeZone));

        // Assert — OriginalDate is projected into the same zone as Date, so forward-age math stays zone-consistent.
        result.ForwardInfo.Should().BeEquivalentTo(new ForwardInfo
        {
            SourceUserId = "42",
            SourceName = "Ada Lovelace",
            OriginalDate = new DateTime(2026, 5, 13, 2, 30, 0, DateTimeKind.Unspecified),
        });
        result.Entities.Should().HaveCount(2);
        result.Entities[0].Should().BeEquivalentTo(new TextEntity { Type = TextEntityType.MentionName, Offset = 0, Length = 5, UserId = "42" });
        result.Entities[1].Should().BeEquivalentTo(new TextEntity { Type = TextEntityType.TextUrl, Offset = 6, Length = 4, Url = "https://example.invalid" });
        result.ViaBotId.Should().Be("99");
        result.GroupedId.Should().Be("777");
        result.IsPinned.Should().BeTrue();
    }

    [Fact]
    public void ToDomain_ForwardWithoutAnOriginalDate_KeepsItUnknownInAZoneAheadOfUtc()
    {
        // Arrange
        var dto = new DtoForwardInfo { SourceName = "News" };

        // Act
        var result = dto.ToDomain(new ZoneTimeline(TestTimeZones.Fixed(TimeSpan.FromHours(3))));

        // Assert
        result.OriginalDate.Should().Be(default);
    }

    [Fact]
    public void ToDomain_WithDtoMessage_UnwrittenEnrichmentFields_MapToDefaults()
    {
        // Arrange — unwritten collections and strings deserialize as null (SkipConstructor skips initializers).
        var dto = new DtoMessage
        {
            MessageId = "message-1",
            Date = new DateTime(2026, 5, 13, 10, 0, 0, DateTimeKind.Utc),
            Media = new DtoMedia(),
            ForwardInfo = null,
            Entities = null,
            ViaBotId = null,
            GroupedId = null,
        };

        // Act
        var result = dto.ToDomain(new ZoneTimeline(TimeZoneInfo.Utc));

        // Assert
        result.ForwardInfo.Should().BeNull();
        result.Entities.Should().BeEmpty();
        result.ViaBotId.Should().BeEmpty();
        result.GroupedId.Should().BeEmpty();
        result.IsPinned.Should().BeFalse();
    }

    [Fact]
    public void ToDomain_WithDtoMedia_MapsEnrichmentFields()
    {
        // Arrange
        var dto = new DtoMedia
        {
            Type = DtoMediaType.Sticker,
            Size = 10,
            DurationSeconds = 3.5,
            FileName = "sticker.webm",
            Url = "https://example.invalid",
            StickerAltEmoji = "😀",
            DiceEmoji = "🎲",
            DiceValue = 6,
        };

        // Act
        var result = dto.ToDomain();

        // Assert
        result.Should().BeEquivalentTo(new Media
        {
            Type = MediaType.Sticker,
            Size = 10,
            DurationSeconds = 3.5,
            FileName = "sticker.webm",
            Url = "https://example.invalid",
            StickerAltEmoji = "😀",
            DiceEmoji = "🎲",
            DiceValue = 6,
        });
    }

    [Fact]
    public void ToDomain_WithDtoMedia_NullStrings_MapToEmpty()
    {
        // Arrange — unwritten string fields deserialize as null.
        var dto = new DtoMedia { Type = DtoMediaType.Photo };

        // Act
        var result = dto.ToDomain();

        // Assert
        result.FileName.Should().BeEmpty();
        result.Url.Should().BeEmpty();
        result.StickerAltEmoji.Should().BeEmpty();
        result.DiceEmoji.Should().BeEmpty();
        result.DurationSeconds.Should().Be(0);
    }

    [Fact]
    public void ToDomain_WithDtoCall_MapsDiscardReason()
    {
        // Arrange
        var dto = new DtoCall { Type = DtoCallType.AudioCall, Duration = 0, DiscardReason = DtoCallDiscardReason.Missed };

        // Act
        var result = dto.ToDomain();

        // Assert
        result.Should().BeEquivalentTo(new Call { Type = CallType.AudioCall, Duration = 0, DiscardReason = CallDiscardReason.Missed });
    }

    [Fact]
    public void ToDomain_WithDtoReaction_PreservesReactorUserIdsInOrder()
    {
        // Arrange
        var dto = new DtoReaction { Emoji = "👍", Count = 3, ReactorUserIds = ["7", "8", "9"] };

        // Act
        var result = dto.ToDomain();

        // Assert
        result.ReactorUserIds.Should().Equal("7", "8", "9");
    }

    [Fact]
    public void ToDomain_WithDtoReaction_NullReactorUserIds_MapsToEmpty()
    {
        // Arrange — an empty repeated field is not written and deserializes as null (SkipConstructor skips the initializer).
        var dto = new DtoReaction { Emoji = "👍", Count = 1, ReactorUserIds = null };

        // Act
        var result = dto.ToDomain();

        // Assert
        result.ReactorUserIds.Should().BeEmpty();
    }

    [Fact]
    public void ToDomain_WithDtoMessage_ConvertsTimestampsFromUtcIntoSelectedTimezone()
    {
        // Arrange
        var utcDate = new DateTime(2026, 5, 13, 23, 30, 0, DateTimeKind.Utc);
        var timeZone = TestTimeZones.Fixed(TimeSpan.FromHours(3));
        var dto = new DtoMessage
        {
            MessageId = "message-1",
            Date = utcDate,
            EditDate = utcDate.AddMinutes(15),
            Media = new DtoMedia(),
        };

        // Act
        var result = dto.ToDomain(new ZoneTimeline(timeZone));

        // Assert — 23:30 UTC becomes 02:30 the next day in UTC+3, so the bucketed hour/day shift accordingly.
        result.Date.Should().Be(new DateTime(2026, 5, 14, 2, 30, 0, DateTimeKind.Unspecified));
        result.Date.Hour.Should().Be(2);
        result.EditDate.Should().Be(new DateTime(2026, 5, 14, 2, 45, 0, DateTimeKind.Unspecified));
    }

    [Fact]
    public void ToDomain_WithDtoMessage_TreatsUnspecifiedTimestampAsUtc()
    {
        // Arrange — provider DTOs may carry Unspecified-kind timestamps (e.g. deserialized exports); treat as UTC.
        var unspecified = new DateTime(2026, 5, 13, 23, 30, 0, DateTimeKind.Unspecified);
        var timeZone = TestTimeZones.Fixed(TimeSpan.FromHours(3));
        var dto = new DtoMessage { MessageId = "message-1", Date = unspecified, Media = new DtoMedia() };

        // Act
        var result = dto.ToDomain(new ZoneTimeline(timeZone));

        // Assert
        result.Date.Should().Be(new DateTime(2026, 5, 14, 2, 30, 0, DateTimeKind.Unspecified));
    }

    [Theory]
    [InlineData(DtoMediaType.None, MediaType.None)]
    [InlineData(DtoMediaType.Photo, MediaType.Photo)]
    [InlineData(DtoMediaType.Video, MediaType.Video)]
    [InlineData(DtoMediaType.Audio, MediaType.Audio)]
    [InlineData(DtoMediaType.Sticker, MediaType.Sticker)]
    [InlineData(DtoMediaType.File, MediaType.File)]
    [InlineData(DtoMediaType.WebLink, MediaType.WebLink)]
    [InlineData(DtoMediaType.Geo, MediaType.Geo)]
    [InlineData(DtoMediaType.VoiceMsg, MediaType.VoiceMsg)]
    [InlineData(DtoMediaType.VideoMsg, MediaType.VideoMsg)]
    [InlineData(DtoMediaType.Other, MediaType.Other)]
    [InlineData(DtoMediaType.Gif, MediaType.Gif)]
    [InlineData(DtoMediaType.Poll, MediaType.Poll)]
    [InlineData(DtoMediaType.Dice, MediaType.Dice)]
    [InlineData(DtoMediaType.Contact, MediaType.Contact)]
    [InlineData(DtoMediaType.SharedReel, MediaType.SharedReel)]
    [InlineData(DtoMediaType.SharedPost, MediaType.SharedPost)]
    [InlineData(DtoMediaType.SharedStory, MediaType.SharedStory)]
    public void ToDomain_WithDtoMediaType_MapsEnumValue(DtoMediaType dto, MediaType expected)
    {
        // Arrange / Act
        var result = dto.ToDomain();

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(DtoCallType.None, CallType.None)]
    [InlineData(DtoCallType.AudioCall, CallType.AudioCall)]
    [InlineData(DtoCallType.VideoCall, CallType.VideoCall)]
    [InlineData(DtoCallType.GroupCall, CallType.GroupCall)]
    public void ToDomain_WithDtoCallType_MapsEnumValue(DtoCallType dto, CallType expected)
    {
        // Arrange / Act
        var result = dto.ToDomain();

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(DtoCallDiscardReason.None, CallDiscardReason.None)]
    [InlineData(DtoCallDiscardReason.Missed, CallDiscardReason.Missed)]
    [InlineData(DtoCallDiscardReason.Busy, CallDiscardReason.Busy)]
    [InlineData(DtoCallDiscardReason.Hangup, CallDiscardReason.Hangup)]
    [InlineData(DtoCallDiscardReason.Disconnect, CallDiscardReason.Disconnect)]
    public void ToDomain_WithDtoCallDiscardReason_MapsEnumValue(DtoCallDiscardReason dto, CallDiscardReason expected)
    {
        // Arrange / Act
        var result = dto.ToDomain();

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(DtoTextEntityType.Mention, TextEntityType.Mention)]
    [InlineData(DtoTextEntityType.MentionName, TextEntityType.MentionName)]
    [InlineData(DtoTextEntityType.Url, TextEntityType.Url)]
    [InlineData(DtoTextEntityType.TextUrl, TextEntityType.TextUrl)]
    [InlineData(DtoTextEntityType.Hashtag, TextEntityType.Hashtag)]
    [InlineData(DtoTextEntityType.BotCommand, TextEntityType.BotCommand)]
    [InlineData(DtoTextEntityType.Code, TextEntityType.Code)]
    [InlineData(DtoTextEntityType.Pre, TextEntityType.Pre)]
    [InlineData(DtoTextEntityType.Spoiler, TextEntityType.Spoiler)]
    [InlineData(DtoTextEntityType.CustomEmoji, TextEntityType.CustomEmoji)]
    [InlineData(DtoTextEntityType.Other, TextEntityType.Other)]
    public void ToDomain_WithDtoTextEntityType_MapsEnumValue(DtoTextEntityType dto, TextEntityType expected)
    {
        // Arrange / Act
        var result = dto.ToDomain();

        // Assert
        result.Should().Be(expected);
    }

    public static TheoryData<ProviderData> DataKinds => [.. Enum.GetValues<ProviderData>()];

    [Theory]
    [MemberData(nameof(DataKinds))]
    public void ToDomain_WithProviderData_GivesEachKindItsNamesake_AndBack(ProviderData kind)
    {
        // Act
        var domain = kind.ToDomain();

        // Assert
        domain.ToString().Should().Be(kind.ToString());
        domain.ToProviderData().Should().Be(kind);
    }

    [Fact]
    public void ToDomain_WithSeveralKindsOfProviderData_KeepsEach() =>
        (ProviderData.ReplyLinks | ProviderData.Edits).ToDomain().Should().Be(SourceData.ReplyLinks | SourceData.Edits);

    [Fact]
    public void ToDomain_WithZonePeriods_ShowsEachDateOfAMessageInTheZoneOfItsOwnMoment()
    {
        // Arrange — sent on a day of the period, forwarded from before it, edited after it.
        var periodZone = TestTimeZones.Fixed(TimeSpan.FromHours(-5));
        var zones = new ZoneTimeline(
            TestTimeZones.Fixed(TimeSpan.FromHours(3)),
            [new ZonePeriod(new DateOnly(2026, 5, 10), new DateOnly(2026, 5, 20), periodZone)]);
        var dto = new DtoMessage
        {
            MessageId = "message-1",
            Date = new DateTime(2026, 5, 13, 10, 0, 0, DateTimeKind.Utc),
            EditDate = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc),
            Media = new DtoMedia(),
            ForwardInfo = new DtoForwardInfo { SourceName = "News", OriginalDate = new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc) },
        };

        // Act
        var result = dto.ToDomain(zones);

        // Assert
        result.Date.Should().Be(new DateTime(2026, 5, 13, 5, 0, 0));
        result.EditDate.Should().Be(new DateTime(2026, 6, 1, 13, 0, 0));
        result.ForwardInfo!.OriginalDate.Should().Be(new DateTime(2026, 5, 1, 13, 0, 0));
    }

    [Fact]
    public void ToDomain_WithZonePeriods_ShowsAJoinDateInTheZoneOfItsDay()
    {
        // Arrange
        var zones = new ZoneTimeline(
            TestTimeZones.Fixed(TimeSpan.FromHours(3)),
            [new ZonePeriod(new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28), TestTimeZones.Fixed(TimeSpan.FromHours(-5)))]);
        var dto = new DtoChatParticipant { UserId = "7", JoinedDate = new DateTime(2026, 2, 10, 12, 0, 0, DateTimeKind.Utc) };

        // Act & Assert
        dto.ToDomain(zones).JoinedDate.Should().Be(new DateTime(2026, 2, 10, 7, 0, 0));
    }

    [Fact]
    public void SourceData_HasNoKindWithoutAProviderPair()
    {
        // Arrange
        var domainKinds = Enum.GetNames<SourceData>().Where(name => name != nameof(SourceData.All));

        // Act & Assert
        domainKinds.Should().BeEquivalentTo(Enum.GetNames<ProviderData>());
        SourceData.All.ToProviderData().ToDomain().Should().Be(SourceData.All);
    }
}
