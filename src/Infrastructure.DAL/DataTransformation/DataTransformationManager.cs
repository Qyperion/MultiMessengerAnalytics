using MultiMessengerAnalytics.Infrastructure.Auth.Settings;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Compression;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Encryption;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Serialization;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Versioning;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Versioning.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Exceptions;

namespace MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation;

public class DataTransformationManager(
    ISerializationService serializationService,
    ICompressionService compressionService,
    IEncryptionService encryptionService,
    IMetadataService metadataService,
    IJwtSettings jwtSettings) : IDataTransformationManager
{
    public byte[] TransformToBytes(object record)
    {
        var serializedRecord = serializationService.Serialize(record);
        var compressedRecord = compressionService.Compress(serializedRecord);
        var encryptedRecord = encryptionService.Encrypt(compressedRecord);

        var metadataContainer = new DtoMetadataContainer
        {
            // The JWT version doubles as the cache format version, deliberately: see JwtSettings.Version.
            Version = jwtSettings.Version,
            Type = record.GetType(),
            Bytes = encryptedRecord,
        };

        var metadataContainerBytes = metadataService.SerializeMetadataContainer(metadataContainer);

        return metadataContainerBytes;
    }

    public object TransformFromBytes(byte[] bytes)
    {
        var metadataContainer = metadataService.DeserializeMetadataContainer(bytes);
        if (metadataContainer.Version != jwtSettings.Version)
            throw new VersionMismatchException();

        var decryptedRecord = encryptionService.Decrypt(metadataContainer.Bytes);
        var decompressedRecord = compressionService.Decompress(decryptedRecord);
        var deserializedRecord = serializationService.Deserialize(decompressedRecord, metadataContainer.Type);

        return deserializedRecord;
    }
}
