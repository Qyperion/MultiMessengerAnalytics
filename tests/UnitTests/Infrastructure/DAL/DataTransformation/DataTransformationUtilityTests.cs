using AwesomeAssertions;

using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Compression;
using MultiMessengerAnalytics.Infrastructure.DAL.Extensions;

using System.Text;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Infrastructure.DAL.DataTransformation;

public class DataTransformationUtilityTests
{
    [Theory]
    [MemberData(nameof(CompressionPayloads))]
    public void DeflateCompressionService_CompressAndDecompress_RoundTripsPayload(byte[] payload)
    {
        // Arrange
        var service = new DeflateCompressionService();

        var compressed = service.Compress(payload);

        // Act
        var decompressed = service.Decompress(compressed);

        // Assert
        decompressed.Should().Equal(payload);
    }

    [Fact]
    public void DeflateCompressionService_DecompressWithInvalidPayload_ThrowsException()
    {
        // Arrange
        var service = new DeflateCompressionService();

        // Act
        var act = () => service.Decompress([0xFF, 0xFF]);

        // Assert
        act.Should().Throw<Exception>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    [InlineData(int.MinValue)]
    public void BytesConvertExtensions_IntConversion_RoundTripsBoundaryValues(int value)
    {
        // Arrange
        var bytes = BytesConvertExtensions.IntToBytes(value);

        // Act
        var result = BytesConvertExtensions.IntFromBytes(bytes);

        // Assert
        result.Should().Be(value);
    }

    public static TheoryData<byte[]> CompressionPayloads =>
    [
        Array.Empty<byte>(),
        Encoding.UTF8.GetBytes("small payload"),
        Enumerable.Range(0, 4096).Select(value => (byte)(value % 251)).ToArray(),
    ];
}
