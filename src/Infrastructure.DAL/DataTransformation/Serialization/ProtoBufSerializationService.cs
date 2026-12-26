using ProtoBuf;

namespace MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Serialization;

public class ProtoBufSerializationService : ISerializationService
{
    public byte[] Serialize<T>(T record)
    {
        using var stream = new MemoryStream();
        Serializer.Serialize(stream, record);
        return stream.ToArray();
    }

    public object Deserialize(byte[] data, Type type)
    {
        using var stream = new MemoryStream(data);
        return Serializer.Deserialize(type, stream);
    }
}
