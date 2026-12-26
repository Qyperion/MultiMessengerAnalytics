namespace MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Compression;

public interface ICompressionService
{
    byte[] Compress(byte[] originalBytes);
    byte[] Decompress(byte[] originalBytes);
}
