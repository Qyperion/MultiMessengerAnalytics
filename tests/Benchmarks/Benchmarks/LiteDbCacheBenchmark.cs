using BenchmarkDotNet.Attributes;

using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Settings;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Compression;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Encryption;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Serialization;
using MultiMessengerAnalytics.Infrastructure.DAL.DataTransformation.Versioning;

using System.Globalization;
using System.Security.Claims;

namespace MultiMessengerAnalytics.Benchmarks.Benchmarks;

/// <summary>Uses a temp-file database.</summary>
[MemoryDiagnoser]
[RankColumn]
public class LiteDbCacheBenchmark
{
    private const int OperationCount = 500;
    private const string StoreName = "BenchStore";

    private string _databasePath = null!;
    private IDataTransformationManager _transformationManager = null!;
    private LiteDatabaseProvider _databaseProvider = null!;
    private LiteDbCacheService _sharedCache = null!;
    private byte[] _payload = null!;

    [Params(false, true)]
    public bool Encrypted { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        // One folder per run: Cleanup deletes it whole, LiteDB's log file included.
        _databasePath = Path.Combine(Path.GetTempPath(), "MultiMessengerAnalytics.Benchmarks", Guid.NewGuid().ToString("N"), "cache.db");
        _transformationManager = new DataTransformationManager(
            new ProtoBufSerializationService(),
            new DeflateCompressionService(),
            Encrypted ? CreateAesEncryption() : new PassThroughEncryptionService(),
            new MetadataService(),
            new JwtSettings { Version = 1, Issuer = "Benchmarks", Key = new string('k', 32) });

        _databaseProvider = new LiteDatabaseProvider();
        _sharedCache = new LiteDbCacheService(_transformationManager, _databaseProvider.Get(_databasePath));
        _payload = Enumerable.Range(0, 256).Select(value => (byte)value).ToArray();
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _sharedCache.Dispose();
        _databaseProvider.Dispose();

        var directory = Path.GetDirectoryName(_databasePath);
        if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    [Benchmark(Baseline = true, Description = "New LiteDatabase per operation")]
    public void FreshDatabasePerOperation()
    {
        for (var index = 0; index < OperationCount; index++)
        {
            var id = string.Create(CultureInfo.InvariantCulture, $"entry-{index}");
            using var database = LiteDatabaseProvider.OpenSharedDatabase(_databasePath);
            using var cache = new LiteDbCacheService(_transformationManager, database);
            cache.SaveRawSync(id, _payload, StoreName);
            _ = cache.GetRaw(id, StoreName).GetAwaiter().GetResult();
        }
    }

    [Benchmark(Description = "Reused shared LiteDatabase")]
    public void ReusedSharedDatabase()
    {
        for (var index = 0; index < OperationCount; index++)
        {
            var id = string.Create(CultureInfo.InvariantCulture, $"entry-{index}");
            _sharedCache.SaveRawSync(id, _payload, StoreName);
            _ = _sharedCache.GetRaw(id, StoreName).GetAwaiter().GetResult();
        }
    }

    private static AesEncryptionService CreateAesEncryption() => new(
        new UserWrapper
        {
            User = new UserPrincipal(new ClaimsIdentity(
                [new Claim(CustomClaimTypes.DecryptionKey, Guid.NewGuid().ToString())],
                authenticationType: "Benchmarks")),
        },
        new AesKeyCache());

    private sealed class PassThroughEncryptionService : IEncryptionService
    {
        public byte[] Encrypt(byte[] plainBytes) => plainBytes;

        public byte[] Decrypt(byte[] encryptedBytes) => encryptedBytes;
    }
}
