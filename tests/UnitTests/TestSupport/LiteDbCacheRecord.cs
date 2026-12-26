using LiteDB;

namespace MultiMessengerAnalytics.UnitTests.TestSupport;

internal sealed class LiteDbCacheRecord
{
    [BsonId]
    public string Id { get; set; } = string.Empty;

    public byte[] Data { get; set; } = [];
}
