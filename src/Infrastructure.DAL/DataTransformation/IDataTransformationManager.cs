namespace MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation;

public interface IDataTransformationManager
{
    byte[] TransformToBytes(object record);
    object TransformFromBytes(byte[] bytes);
}
