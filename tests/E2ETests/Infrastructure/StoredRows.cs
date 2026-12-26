using LiteDB;

using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using System.Security.Cryptography;

namespace MultiMessengerAnalytics.E2ETests.Infrastructure;

/// <summary>What a data folder holds of its accounts and their chats, row by row: a name for each row and a hash of its
/// bytes. Read past the app's services, and beside a running host as the hosts read beside each other.</summary>
public static class StoredRows
{
    private static readonly string[] Files = ["auth.db", "cache.db"];

    public static IReadOnlyDictionary<string, string> Read(string dataDirectory)
    {
        var rows = new Dictionary<string, string>();
        foreach (var file in Files)
        {
            using var database = LiteDatabaseProvider.OpenSharedDatabase(Path.Combine(dataDirectory, file));
            foreach (var collection in database.GetCollectionNames())
            {
                foreach (var row in database.GetCollection(collection).FindAll())
                    rows[$"{file} › {collection} › {row["_id"]}"] = Convert.ToHexString(SHA256.HashData(BsonSerializer.Serialize(row)));
            }
        }

        return rows;
    }

    /// <summary>The rows that are only on one side or differ.</summary>
    public static IReadOnlyList<string> Changed(IReadOnlyDictionary<string, string> before, IReadOnlyDictionary<string, string> after) =>
        [.. before.Except(after).Concat(after.Except(before)).Select(row => row.Key).Distinct().Order(StringComparer.Ordinal)];
}
