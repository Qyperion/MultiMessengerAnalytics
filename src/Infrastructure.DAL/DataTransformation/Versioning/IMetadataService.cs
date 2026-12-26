using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Versioning.Models;

namespace MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Versioning;

public interface IMetadataService
{
    byte[] SerializeMetadataContainer(DtoMetadataContainer metadata);
    DtoMetadataContainer DeserializeMetadataContainer(byte[] containerBytes);
}
