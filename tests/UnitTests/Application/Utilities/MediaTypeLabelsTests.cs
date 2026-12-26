using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models.Messages;
using MultiMessengerAnalytics.Application.Models.MessagesSearching;
using MultiMessengerAnalytics.Application.Utilities;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.TestSupport;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Utilities;

public sealed class MediaTypeLabelsTests : IDisposable
{
    private readonly CultureScope _culture = CultureScope.Invariant();

    public void Dispose() => _culture.Dispose();

    private static readonly IReadOnlyDictionary<MediaType, (string Singular, string Plural)> Expected =
        new Dictionary<MediaType, (string, string)>
        {
            [MediaType.None] = ("Text", "Text"),
            [MediaType.Photo] = ("Photo", "Photos"),
            [MediaType.Video] = ("Video", "Videos"),
            [MediaType.Audio] = ("Audio", "Audio"),
            [MediaType.Sticker] = ("Sticker", "Stickers"),
            [MediaType.File] = ("File", "Files"),
            [MediaType.WebLink] = ("Link preview", "Links"),
            [MediaType.Geo] = ("Location", "Locations"),
            [MediaType.VoiceMsg] = ("Voice message", "Voice messages"),
            [MediaType.VideoMsg] = ("Video message", "Video messages"),
            [MediaType.Other] = ("Other", "Other"),
            [MediaType.Gif] = ("GIF", "GIFs"),
            [MediaType.Poll] = ("Poll", "Polls"),
            [MediaType.Dice] = ("Dice", "Dice"),
            [MediaType.Contact] = ("Contact", "Contacts"),
            [MediaType.SharedReel] = ("Shared reel", "Shared reels"),
            [MediaType.SharedPost] = ("Shared post", "Shared posts"),
            [MediaType.SharedStory] = ("Story", "Stories"),
        };

    [Fact]
    public void EveryMediaType_HasADisplayName_SoNoEnumNameReachesTheScreen()
    {
        // Arrange
        var types = Enum.GetValues<MediaType>();

        // Assert
        Expected.Keys.Should().BeEquivalentTo(types, "a new media type needs a display name before it ships");
        foreach (var type in types)
        {
            MediaTypeLabels.Singular(type).Should().Be(Expected[type].Singular);
            MediaTypeLabels.Plural(type).Should().Be(Expected[type].Plural);
        }
    }

    [Fact]
    public void PluralOfMessages_IsThePlural_ExceptLinkPreviewsApartFromTheLinksCount()
    {
        // Assert
        foreach (var type in Enum.GetValues<MediaType>().Where(type => type != MediaType.WebLink))
            MediaTypeLabels.PluralOfMessages(type).Should().Be(MediaTypeLabels.Plural(type));
        MediaTypeLabels.PluralOfMessages(MediaType.WebLink).Should().Be("Link previews");
    }

    [Fact]
    public void SearchFilter_ShowsDisplayNames_AndKeepsEnumNamesAsValues()
    {
        // Act
        var values = MediaSearchOptions.MediaTypesOf(MediaTypeSet.Attachments).ToList();

        // Assert
        values.Should().OnlyContain(value => Enum.IsDefined(Enum.Parse<MediaType>(value)));
        values.Select(MediaSearchOptions.MediaTypeLabel).Should().Equal(
            "Photo", "Video", "Audio", "Sticker", "File", "Link preview", "Location", "Voice message", "Video message", "Other",
            "GIF", "Poll", "Dice", "Contact");
        MediaSearchOptions.MediaTypeLabel("typed by hand").Should().Be("typed by hand");
    }

    [Fact]
    public void SearchFilter_OffersOnlyTheTypesTheSourceHas()
    {
        // Arrange
        var types = MediaTypeSet.Of([MediaType.Photo, MediaType.SharedReel, MediaType.SharedStory]);

        // Act
        var labels = MediaSearchOptions.MediaTypesOf(types).Select(MediaSearchOptions.MediaTypeLabel);

        // Assert
        labels.Should().Equal("Photo", "Shared reel", "Story");
    }

    [Theory]
    [InlineData(MediaType.None, 0, "—")]
    [InlineData(MediaType.WebLink, 0, "Link preview")]
    [InlineData(MediaType.Photo, 2048, "Photo · 2.0 KB")]
    public void SearchResultRow_NamesItsAttachment_AndShowsADashWithoutOne(MediaType type, long size, string expected)
    {
        // Arrange
        var message = new Message { MessageId = "1", FromId = "user", Media = new Media { Type = type, Size = size } };

        // Act
        var row = new MessageViewModel(message, "Sender");

        // Assert
        row.MediaText.Should().Be(expected);
    }
}
