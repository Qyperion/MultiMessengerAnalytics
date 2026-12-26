using LiteDB;

using MultiMessengerAnalytics.Infrastructure.Auth.Settings;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Compression;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Encryption;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Serialization;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Versioning;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

internal static class TestCaches
{
    // As the stores of the app: LiteDB's first-time mapping of a type is not safe across threads.
    static TestCaches() => BsonMapper.Global.Entity<LiteDbCacheRecord>();

    /// <param name="version">The cache schema version the pipeline stamps on every record.</param>
    public static JwtSettings Settings(int version = 1) => new()
    {
        Version = version,
        Issuer = "UnitTests",
        Key = new string('k', 32),
    };

    public static DataTransformationManager TransformationManager(IEncryptionService? encryption = null, int version = 1) => new(
        new ProtoBufSerializationService(),
        new DeflateCompressionService(),
        encryption ?? new PassThroughEncryptionService(),
        new MetadataService(),
        Settings(version));

    public static LiteDbCacheService Open(LiteDatabase database, IEncryptionService? encryption = null)
        => new(TransformationManager(encryption), database);

    public static void SeedRaw(string databasePath, string storeName, string id, byte[] data)
    {
        using var database = new LiteDatabase(databasePath);
        database.GetCollection<LiteDbCacheRecord>(storeName).Upsert(new LiteDbCacheRecord { Id = id, Data = data });
    }

    public static byte[] ReadRaw(string databasePath, string storeName, string id)
    {
        using var database = new LiteDatabase(databasePath);
        return database.GetCollection<LiteDbCacheRecord>(storeName).FindById(id).Data;
    }
}
