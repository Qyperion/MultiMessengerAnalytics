using System.IO.Compression;

namespace MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Compression;

public class DeflateCompressionService : ICompressionService
{
    public byte[] Compress(byte[] originalBytes)
    {
        using var compressed = new MemoryStream();
        using (var deflate = new DeflateStream(compressed, CompressionMode.Compress))
            deflate.Write(originalBytes);

        return compressed.ToArray();
    }

    public byte[] Decompress(byte[] originalBytes)
    {
        using var decompressed = new MemoryStream();
        using var deflate = new DeflateStream(new MemoryStream(originalBytes), CompressionMode.Decompress);
        deflate.CopyTo(decompressed);

        return decompressed.ToArray();
    }
}
