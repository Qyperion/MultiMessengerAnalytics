using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Components.Visual.WrappedSlides;
using MultiMessengerAnalytics.Application.Models.Wrapped;
using MultiMessengerAnalytics.Application.Styling;
using MultiMessengerAnalytics.Domain.DataAnalysis.Dialog;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Components.Visual.WrappedSlides;

public class WrappedColorsTests
{
    private const string OwnerId = "1";

    [Fact]
    public void DeckColors_KeepTheMapsVividColors_AndLeaveTheFoldedMembersOut()
    {
        // Arrange
        var colorMap = new Dictionary<string, string>
        {
            ["3"] = UserColorsPalette.Primary,
            [OwnerId] = UserColorsPalette.Secondary,
            ["5"] = UserColorsPalette.Others,
        };

        // Act
        var colors = WrappedColors.DeckColorsOf(colorMap, OwnerId);

        // Assert
        colors.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["3"] = UserColorsPalette.Primary,
            [OwnerId] = UserColorsPalette.Secondary,
        });
    }

    [Theory]
    [InlineData("#9254de", "var(--wr-group-cool)")]
    [InlineData("#b37feb", "var(--wr-group-cool)")]
    [InlineData("#eb2f96", null)]
    [InlineData("#f759ab", null)]
    [InlineData("#597ef7", null)]
    [InlineData("#1890ff", null)]
    [InlineData("#bfbfbf", null)]
    public void GroupColor_TurnsGreyBlue_BesideAPurpleOwner(string ownerColor, string? groupColor)
    {
        // Act & Assert
        WrappedColors.GroupColorBeside(ownerColor).Should().Be(groupColor);
    }

    [Theory]
    [InlineData("#0d1024")]
    [InlineData("#3a1d4f")]
    public void DeckColors_OfEveryPaletteColor_ReadOnTheCanvas_AndStayApart(string canvas)
    {
        // Arrange — the canvas and the lightest spot of a group's.
        var colorMap = UserColorsPalette.Series.Index().ToDictionary(entry => $"{entry.Index}", entry => entry.Item);

        // Act
        var colors = WrappedColors.DeckColorsOf(colorMap, ownerId: "0");

        // Assert
        colors.Values.Should().OnlyHaveUniqueItems();
        colors.Values.Should().AllSatisfy(color => Contrast(color, canvas).Should().BeGreaterThanOrEqualTo(3, color));
        colors["0"].Should().Be(UserColorsPalette.Primary, "a color that reads is kept");
    }

    private static double Contrast(string color, string canvas) =>
        (HexColor.Parse(color).RelativeLuminance + 0.05) / (HexColor.Parse(canvas).RelativeLuminance + 0.05);

    [Fact]
    public void DeckColors_OfAFoldedOwner_TakeTheFirstColorNoMemberHolds()
    {
        // Arrange
        var colorMap = new Dictionary<string, string>
        {
            ["3"] = UserColorsPalette.Primary,
            ["4"] = UserColorsPalette.Secondary,
            [OwnerId] = UserColorsPalette.Others,
        };

        // Act
        var colors = WrappedColors.DeckColorsOf(colorMap, OwnerId);

        // Assert
        colors[OwnerId].Should().Be(UserColorsPalette.Series[2]);
    }

    [Fact]
    public void DeckColors_OfAnOwnerTheMapLeavesOut_TakeTheOwnersBlue_WhenNoMemberHoldsIt()
    {
        // Act
        var colors = WrappedColors.DeckColorsOf(new Dictionary<string, string> { ["3"] = UserColorsPalette.Secondary }, OwnerId);

        // Assert
        colors[OwnerId].Should().Be(UserColorsPalette.Primary);
    }

    [Fact]
    public void Of_GivesAGroupsMemberTheirDeckColor_AndAFoldedMemberThePeaks()
    {
        // Arrange
        var data = new WrappedYearData
        {
            Kind = DialogKind.Group,
            RecipientName = "Hikers",
            Owner = new WrappedPerson { UserId = OwnerId, Name = "Alice", IsOwner = true },
            MemberColors = new Dictionary<string, string> { ["3"] = "#fa8c16", [OwnerId] = "#52c41a" },
        };

        // Act & Assert
        WrappedColors.Of(data, "3").Should().Be("#fa8c16");
        WrappedColors.Of(data, OwnerId).Should().Be("#52c41a");
        WrappedColors.Of(data, "5").Should().Be(WrappedColors.Peak);
    }

    [Theory]
    [InlineData("#faad14", BarLabel.Dark)]
    [InlineData("#722ed1", BarLabel.Light)]
    [InlineData(WrappedColors.Owner, "var(--wr-on-fill)")]
    public void TextOn_AMembersFill_IsDarkOrWhiteByItsLightness_AndOnTheCanvasColorsTheDecksDark(string fill, string text)
    {
        // Act & Assert
        WrappedColors.TextOn(fill).Should().Be(text);
    }
}
