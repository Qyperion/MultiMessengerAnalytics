using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider.Extensions;
using MultiMessengerAnalytics.ConversationProvider.Telegram.Providers.WTelegram;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.Extensions;

public class ImageExtensionsTests
{
    private static readonly byte[] Payload = [0x00, 0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77];

    public static TheoryData<byte[], string> KnownFormats => new()
    {
        { [0xFF, 0xD8, 0xFF, 0xE0], "image/jpeg" },
        { [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], "image/png" },
        { "GIF87a"u8.ToArray(), "image/gif" },
        { "GIF89a"u8.ToArray(), "image/gif" },
        { [.."RIFF"u8, 0x24, 0x00, 0x00, 0x00, .."WEBP"u8], "image/webp" },
    };

    public static TheoryData<byte[]> UnknownFormats => new()
    {
        { "II*\0"u8.ToArray() },
        { "BM"u8.ToArray() },
        { [.."RIFF"u8, 0x24, 0x00, 0x00, 0x00, .."WAVE"u8] },
        { "RIFF"u8.ToArray() },
        { [0xFF, 0xD8] },
    };

    [Theory]
    [MemberData(nameof(KnownFormats))]
    public void ToImageDataUri_KnownFormat_KeepsTheBytesAndNamesTheirMediaType(byte[] signature, string mediaType)
    {
        // Arrange
        byte[] image = [.. signature, .. Payload];

        // Act
        var dataUri = image.ToImageDataUri();

        // Assert
        dataUri.Should().Be($"data:{mediaType};base64,{Convert.ToBase64String(image)}");
    }

    [Theory]
    [MemberData(nameof(UnknownFormats))]
    public void ToImageDataUri_UnknownFormat_ReturnsNull(byte[] image)
    {
        // Act
        var dataUri = image.ToImageDataUri();

        // Assert
        dataUri.Should().BeNull();
    }

    [Fact]
    public void ToImageDataUri_NullOrEmptyBytes_ReturnsNull()
    {
        // Arrange
        byte[]? missing = null;
        byte[] empty = [];

        // Act & Assert
        missing.ToImageDataUri().Should().BeNull();
        empty.ToImageDataUri().Should().BeNull();
    }

    [Fact]
    public void ToImageDataUri_InflatedStrippedThumbnail_IsAJpeg()
    {
        // Arrange
        byte[] stripped = [0x01, 0x28, 0x28, .. Payload];

        // Act
        var dataUri = StrippedThumbnail.Inflate(stripped).ToImageDataUri();

        // Assert
        dataUri.Should().StartWith("data:image/jpeg;base64,");
    }
}
