using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram.Mapping;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using TL;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram.Providers.WTelegram.Mapping;

public class MediaMappingExtensionsTests
{
    [Theory]
    [InlineData("video/mp4", DtoMediaType.Video)]
    [InlineData("image/webp", DtoMediaType.Sticker)]
    [InlineData("image/png", DtoMediaType.Photo)]
    [InlineData("audio/ogg", DtoMediaType.VoiceMsg)]
    [InlineData("audio/mpeg", DtoMediaType.Audio)]
    [InlineData("application/pdf", DtoMediaType.File)]
    [InlineData("VIDEO/mp4", DtoMediaType.Video)]
    [InlineData("IMAGE/WEBP", DtoMediaType.Sticker)]
    [InlineData("IMAGE/PNG", DtoMediaType.Photo)]
    [InlineData("Audio/OGG; codecs=opus", DtoMediaType.VoiceMsg)]
    [InlineData("Audio/MPEG", DtoMediaType.Audio)]
    [InlineData("image/jpeg; name=video.jpg", DtoMediaType.Photo)]
    [InlineData("application/vnd.example.video", DtoMediaType.File)]
    public void ToDto_MessageMediaDocument_MapsMimeTypes(string mimeType, DtoMediaType expectedType)
    {
        // Arrange
        using var culture = CultureScope.Use("tr-TR");
        var media = new MessageMediaDocument
        {
            document = new Document { mime_type = mimeType, size = 123 }
        };

        // Act
        var dto = media.ToDto();

        // Assert
        dto.Type.Should().Be(expectedType);
        dto.Size.Should().Be(123);
    }

    [Fact]
    public void ToDto_MessageMediaDocumentRoundVideo_MapsVideoMessage()
    {
        // Arrange
        var media = new MessageMediaDocument
        {
            document = new Document
            {
                mime_type = "video/mp4",
                attributes = [new DocumentAttributeVideo { flags = DocumentAttributeVideo.Flags.round_message }],
            }
        };

        // Act
        var dto = media.ToDto();

        // Assert
        dto.Type.Should().Be(DtoMediaType.VideoMsg);
    }

    [Theory]
    [InlineData(typeof(MessageMediaGeo), DtoMediaType.Geo)]
    [InlineData(typeof(MessageMediaGeoLive), DtoMediaType.Geo)]
    [InlineData(typeof(MessageMediaVenue), DtoMediaType.Geo)]
    [InlineData(typeof(MessageMediaWebPage), DtoMediaType.WebLink)]
    [InlineData(typeof(MessageMediaContact), DtoMediaType.Contact)]
    [InlineData(typeof(MessageMediaPoll), DtoMediaType.Poll)]
    public void ToDto_MessageMediaKnownTypes_MapsExpectedType(Type mediaType, DtoMediaType expectedType)
    {
        // Arrange
        var media = (MessageMedia)Activator.CreateInstance(mediaType)!;

        // Act
        var dto = media.ToDto();

        // Assert
        dto.Type.Should().Be(expectedType);
    }

    /// <summary>The votes of "Yes" and "No" as Telegram gives them: null for an answer not among the results, a negative
    /// number for one it gives without its votes.</summary>
    public static TheoryData<string, int?, int?[], int?[]> PollVotes => new()
    {
        { "voted", 12, [9, 3], [9, 3] },
        { "an answer no one chose is not among them", 9, [9, null], [9, 0] },
        { "the account did not vote", 12, [null, null], [null, null] },
        { "kept back until the poll closes", 12, [-1, -1], [null, null] },
        { "no one voted yet", 0, [null, null], [0, 0] },
        { "nothing told", null, [null, null], [null, null] },
    };

    [Theory]
    [MemberData(nameof(PollVotes))]
    public void ToDto_Poll_TellsTheVotesOfAnAnswer_OnlyWhereTelegramDoes(string poll, int? total, int?[] votes, int?[] expected)
    {
        // Arrange
        string[] options = ["1", "2"];
        var results = new PollResults
        {
            flags = total is null ? default : PollResults.Flags.has_total_voters,
            total_voters = total ?? 0,
            results =
            [
                .. options.Zip(votes).Where(answer => answer.Second is not null).Select(answer => new PollAnswerVoters
                {
                    option = answer.First,
                    flags = answer.Second >= 0 ? PollAnswerVoters.Flags.has_voters : default,
                    voters = Math.Max(answer.Second ?? 0, 0),
                }),
            ],
        };
        MessageMedia media = new MessageMediaPoll
        {
            poll = new Poll { answers = [.. options.Select(option => new PollAnswer { option = option, text = new TextWithEntities { text = option } })] },
            results = results,
        };

        // Act
        var dto = media.ToDto().Poll!;

        // Assert
        dto.TotalVoters.Should().Be(total, poll);
        dto.Options!.Select(option => option.Voters).Should().Equal(expected, poll);
    }

    [Fact]
    public void ToDto_StickerAttribute_WinsOverMimeSniffing()
    {
        // Animated stickers report application/x-tgsticker (and webm ones a video mime); the attribute is authoritative.

        // Arrange
        var media = new MessageMediaDocument
        {
            document = new Document
            {
                mime_type = "application/x-tgsticker",
                size = 10,
                attributes = [new DocumentAttributeSticker { alt = "😀" }],
            }
        };

        // Act
        var dto = media.ToDto();

        // Assert
        dto.Type.Should().Be(DtoMediaType.Sticker);
        dto.StickerAltEmoji.Should().Be("😀");
    }

    [Fact]
    public void ToDto_AnimatedAttribute_MapsGifInsteadOfVideo()
    {
        // Arrange
        var media = new MessageMediaDocument
        {
            document = new Document
            {
                mime_type = "video/mp4",
                attributes = [new DocumentAttributeAnimated(), new DocumentAttributeVideo { duration = 3.5 }],
            }
        };

        // Act
        var dto = media.ToDto();

        // Assert
        dto.Type.Should().Be(DtoMediaType.Gif);
        dto.DurationSeconds.Should().Be(3.5);
    }

    [Fact]
    public void ToDto_VoiceFlag_MapsVoiceMessageRegardlessOfMime()
    {
        // Arrange
        var media = new MessageMediaDocument
        {
            document = new Document
            {
                mime_type = "audio/mpeg",
                attributes = [new DocumentAttributeAudio { duration = 42, flags = DocumentAttributeAudio.Flags.voice }],
            }
        };

        // Act
        var dto = media.ToDto();

        // Assert
        dto.Type.Should().Be(DtoMediaType.VoiceMsg);
        dto.DurationSeconds.Should().Be(42);
    }

    [Fact]
    public void ToDto_AudioAttributeWithoutVoiceFlag_MapsAudioWithDuration()
    {
        // Arrange
        var media = new MessageMediaDocument
        {
            document = new Document
            {
                mime_type = "audio/ogg",
                attributes = [new DocumentAttributeAudio { duration = 180 }],
            }
        };

        // Act
        var dto = media.ToDto();

        // An audio/ogg mime sniff would call this a voice message; the attribute knows better.

        // Assert
        dto.Type.Should().Be(DtoMediaType.Audio);
        dto.DurationSeconds.Should().Be(180);
    }

    [Fact]
    public void ToDto_VideoAttribute_MapsDurationAndFileName()
    {
        // Arrange
        var media = new MessageMediaDocument
        {
            document = new Document
            {
                mime_type = "video/mp4",
                size = 2048,
                attributes =
                [
                    new DocumentAttributeVideo { duration = 12.5 },
                    new DocumentAttributeFilename { file_name = "clip.mp4" },
                ],
            }
        };

        // Act
        var dto = media.ToDto();

        // Assert
        dto.Type.Should().Be(DtoMediaType.Video);
        dto.DurationSeconds.Should().Be(12.5);
        dto.FileName.Should().Be("clip.mp4");
        dto.Size.Should().Be(2048);
    }

    [Fact]
    public void ToDto_WebPagePreview_MapsUrlOnlyWhenLoaded()
    {
        // Arrange & Act
        var loaded = new MessageMediaWebPage { webpage = new WebPage { url = "https://example.invalid/page" } };
        var pending = new MessageMediaWebPage { webpage = new WebPagePending() };

        // Assert
        loaded.ToDto().Url.Should().Be("https://example.invalid/page");
        pending.ToDto().Url.Should().BeNullOrEmpty();
    }

    [Fact]
    public void ToDto_MessageMediaDice_MapsEmojiAndValue()
    {
        // Arrange
        var media = new MessageMediaDice { emoticon = "🎲", value = 6 };

        // Act
        var dto = media.ToDto();

        // Assert
        dto.Type.Should().Be(DtoMediaType.Dice);
        dto.DiceEmoji.Should().Be("🎲");
        dto.DiceValue.Should().Be(6);
    }

    [Fact]
    public void ToDto_MessageMediaPhoto_UsesLargestPhotoSize()
    {
        // Arrange
        var media = new MessageMediaPhoto
        {
            photo = new Photo
            {
                sizes =
                [
                    new PhotoSize { size = 10 },
                    new PhotoSize { size = 30 },
                    new PhotoCachedSize { bytes = [1, 2, 3, 4, 5] },
                ]
            }
        };

        // Act
        var dto = media.ToDto();

        // Assert
        dto.Type.Should().Be(DtoMediaType.Photo);
        dto.Size.Should().Be(30);
    }
}
