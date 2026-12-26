using System.Buffers.Binary;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Extensions;

public static class BytesConvertExtensions
{
    public static byte[] IntToBytes(int number)
    {
        byte[] bytes = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, number);
        return bytes;
    }

    public static int IntFromBytes(ReadOnlySpan<byte> bytes)
    {
        return BinaryPrimitives.ReadInt32LittleEndian(bytes);
    }
}
