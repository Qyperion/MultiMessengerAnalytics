namespace MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Serialization;

public interface ISerializationService
{
    byte[] Serialize<T>(T record);
    object Deserialize(byte[] data, Type type);
}
