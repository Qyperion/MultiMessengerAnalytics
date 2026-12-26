using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.Models;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Styling;

public class MediaTypeColorsTests
{
    [Fact]
    public void EveryType_HasAHueOfItsOwn_AndOtherTheNeutral()
    {
        // Act
        var colors = Enum.GetValues<MediaType>().Where(type => type != MediaType.Other).Select(MediaTypeColors.Of).ToList();

        // Assert
        colors.Should().OnlyHaveUniqueItems();
        colors.Should().NotContain(UserColorsPalette.Others);
        MediaTypeColors.Of(MediaType.Other).Should().Be(UserColorsPalette.Others);
        MediaTypeColors.Of(MediaType.None).Should().Be(SeriesColorsPalette.WholeConversation);
    }
}
