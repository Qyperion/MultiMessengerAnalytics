using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Services;
using MultiMessengerAnalytics.ConversationProvider.Models.Conversations;

using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Services;

public class AvatarGeneratorTests
{
    private const string SvgDataUriPrefix = "data:image/svg+xml;base64,";
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    [Fact]
    public void GenerateAvatar_WithSameUser_ReturnsStableSvgDataUri()
    {
        // Arrange
        var generator = new AvatarGenerator();
        var user = CreateUser("user-1", "Ada", "Lovelace");

        // Act
        var firstAvatar = generator.GenerateAvatar(user);
        var secondAvatar = generator.GenerateAvatar(user);

        // Assert
        firstAvatar.Should().StartWith(SvgDataUriPrefix);
        secondAvatar.Should().Be(firstAvatar);
    }

    [Fact]
    public void GenerateAvatar_WithDifferentUsers_ReturnsDifferentImages()
    {
        // Arrange
        var generator = new AvatarGenerator();
        var firstUser = CreateUser("user-1", "Ada", "Lovelace");
        var secondUser = CreateUser("user-2", "Grace", "Hopper");

        // Act
        var firstAvatar = generator.GenerateAvatar(firstUser);
        var secondAvatar = generator.GenerateAvatar(secondUser);

        // Assert
        secondAvatar.Should().NotBe(firstAvatar);
    }

    [Fact]
    public void GenerateAvatar_UsesDeterministicHashForBackgroundColor()
    {
        // Arrange
        var generator = new AvatarGenerator();
        var user = CreateUser("user-1", "Ada", "Lovelace");

        // Act
        var svg = ParseSvg(generator.GenerateAvatar(user));

        // Assert
        svg.Element(Svg + "rect")!.Attribute("fill")!.Value.Should().Be(GetExpectedBackgroundColor(user));
    }

    [Theory]
    [InlineData("Ada", "Lovelace", "AL")]
    [InlineData("ada", "lovelace", "AL")]
    [InlineData("Ада", "Лавлейс", "АЛ")]
    [InlineData("\"Ada\"", "1ovelace", "AO")]
    [InlineData("Ada", "", "A")]
    public void GenerateAvatar_DrawsTheFirstLetterOfEachWordInUpperCase(string firstName, string lastName, string initials)
    {
        // Arrange
        var generator = new AvatarGenerator();
        var user = CreateUser("user-1", firstName, lastName);

        // Act
        var svg = ParseSvg(generator.GenerateAvatar(user));

        // Assert
        var text = svg.Element(Svg + "text")!;
        text.Value.Should().Be(initials);
        text.Attribute("fill")!.Value.Should().Be("#FFFFFF");
    }

    [Theory]
    [InlineData("Ada", "Lovelace", "80")]
    [InlineData("Ada Byron", "Lovelace", "53")]
    [InlineData("Ada Augusta Byron", "Lovelace", "40")]
    public void GenerateAvatar_ShrinksTheFontPastTwoInitials(string firstName, string lastName, string fontSize)
    {
        // Arrange
        var generator = new AvatarGenerator();
        var user = CreateUser("user-1", firstName, lastName);

        // Act
        var svg = ParseSvg(generator.GenerateAvatar(user));

        // Assert
        svg.Element(Svg + "text")!.Attribute("font-size")!.Value.Should().Be(fontSize);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("+380509990002", "")]
    [InlineData("\U0001F600", "\U0001F389")]
    [InlineData("007", "42")]
    public void GenerateAvatar_WithoutLetters_DrawsThePersonGlyphInsteadOfText(string firstName, string lastName)
    {
        // Arrange
        var generator = new AvatarGenerator();
        var user = CreateUser("user-1", firstName, lastName);

        // Act
        var svg = ParseSvg(generator.GenerateAvatar(user));

        // Assert
        svg.Element(Svg + "rect").Should().NotBeNull();
        svg.Element(Svg + "text").Should().BeNull();
        var glyph = svg.Element(Svg + "svg")!;
        glyph.Attribute("x")!.Value.Should().Be("44");
        glyph.Attribute("width")!.Value.Should().Be("72");
        glyph.Element(Svg + "path")!.Attribute("fill")!.Value.Should().Be("#FFFFFF");
    }

    [Fact]
    public void GenerateAvatar_WithLetters_DrawsNoPersonGlyph()
    {
        // Arrange
        var generator = new AvatarGenerator();
        var user = CreateUser("user-1", "+380", "Ada");

        // Act
        var svg = ParseSvg(generator.GenerateAvatar(user));

        // Assert
        svg.Element(Svg + "text")!.Value.Should().Be("A");
        svg.Element(Svg + "svg").Should().BeNull();
    }

    private static DtoUser CreateUser(string id, string firstName, string lastName) =>
        new()
        {
            Id = id,
            FirstName = firstName,
            LastName = lastName,
        };

    private static XElement ParseSvg(string dataUri)
    {
        dataUri.Should().StartWith(SvgDataUriPrefix);
        var svgText = Encoding.UTF8.GetString(Convert.FromBase64String(dataUri[SvgDataUriPrefix.Length..]));
        var svg = XElement.Parse(svgText);
        svg.Name.Should().Be(Svg + "svg");
        return svg;
    }

    private static string GetExpectedBackgroundColor(DtoUser user)
    {
        var hashSource = user.FullName;
        var foregroundBrightness = GetBrightness(255, 255, 255);

        byte[] hashBytes;
        do
        {
            hashSource += user.Id;
            hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(hashSource));
        } while (Math.Abs(foregroundBrightness - GetBrightness(hashBytes[0], hashBytes[1], hashBytes[2])) < 0.5f);

        return $"#{Convert.ToHexString(hashBytes, 0, 3)}";
    }

    private static float GetBrightness(byte r, byte g, byte b) => (r * 0.299f + g * 0.587f + b * 0.114f) / 256f;
}
