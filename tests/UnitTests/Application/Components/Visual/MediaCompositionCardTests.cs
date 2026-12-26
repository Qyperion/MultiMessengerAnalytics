using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Core;
using MultiMessengerAnalytics.Domain.DataAnalysis.Modules.Media;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual;

public class MediaCompositionCardTests
{
    [Fact]
    public void Donut_RanksTypesBusiestFirst_InEachTypesMediaColor_AndLeavesLinksOff()
    {
        // Arrange
        var media = new MediaStatistics(new MessagesCache(
        [
            WithMedia(MediaType.Photo),
            WithMedia(MediaType.Video),
            WithMedia(MediaType.Video),
            WithMedia(MediaType.Video),
            WithMedia(MediaType.Sticker),
            WithMedia(MediaType.Sticker),
            WithText("See https://example.com and https://example.org"),
        ]));
        media.LinksCount.Should().Be(2);

        // Act
        var card = Card.For(media);

        // Assert
        card.SliceTypes.Should().Equal(MediaType.Video, MediaType.Sticker, MediaType.Photo);
        card.SliceValues.Should().Equal(3, 2, 1);
        card.Colors.Should().Equal(
            MediaTypeColors.Of(MediaType.Video), MediaTypeColors.Of(MediaType.Sticker), MediaTypeColors.Of(MediaType.Photo));
    }

    [Fact]
    public void Donut_HasNoSlices_WhenThereIsNoMedia()
    {
        // Arrange
        var media = new MediaStatistics(new MessagesCache([WithText("See https://example.com")]));

        // Act
        var card = Card.For(media);

        // Assert
        card.SliceTypes.Should().BeEmpty();
    }

    private static Message WithMedia(MediaType type) => new()
    {
        MessageId = Guid.NewGuid().ToString(),
        Date = new DateTime(2024, 1, 1, 10, 0, 0),
        Media = new Media { Type = type },
    };

    private static Message WithText(string text) => new()
    {
        MessageId = Guid.NewGuid().ToString(),
        Date = new DateTime(2024, 1, 1, 10, 0, 0),
        Text = text,
    };

    private sealed class Card : MediaCompositionCardComponent
    {
        public static Card For(MediaStatistics media)
        {
            var card = new Card { Media = media };
            card.OnParametersSet();
            return card;
        }

        public IReadOnlyList<MediaType> SliceTypes => [.. Slices.Select(slice => slice.Type)];
        public IReadOnlyList<int> SliceValues => [.. Slices.Select(slice => slice.Value)];
        public IReadOnlyList<string> Colors => DonutOptions.Colors ?? [];
    }
}
