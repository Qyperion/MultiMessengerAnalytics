using LiteDB;

using MultiMessengerAnalytics.Infrastructure.Auth.Models;
using MultiMessengerAnalytics.Infrastructure.Auth.Services;

using System.Reflection;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Auth;

public sealed class LiteDbSessionStore(LiteDatabase sharedDb) : ISessionStore
{
    private const string SessionsCollection = "sessions";

    // Built whole before any store reads with it: LiteDB's first-time mapping of a type is not safe across threads.
    private static readonly BsonMapper Mapper = CreateMapper();

    // LiteDB writes an empty string as null, so an account without a name or a number reads back without either.
    private static readonly string[] TextsNeverNull = [.. SessionTextsNeverNull()];

    private ILiteCollection<BsonDocument> Sessions => sharedDb.GetCollection(SessionsCollection);

    public IReadOnlyList<SessionInfo> List() =>
        [.. Sessions.FindAll().Select(ToInfo).OrderByDescending(session => session.LastUsedAt)];

    public SessionInfo? Get(string sessionId)
    {
        if (string.IsNullOrEmpty(sessionId))
            return null;

        return Sessions.FindById(sessionId) is { } document ? ToInfo(document) : null;
    }

    public void Upsert(SessionInfo session)
    {
        if (session is null || string.IsNullOrEmpty(session.SessionId))
            return;

        var document = Mapper.ToDocument(session);
        if (!session.IsKeyLost)
            document[nameof(SessionInfo.DecryptionKey)] = AccountSecret.Protect(session.DecryptionKey);
        Sessions.Upsert(document);
    }

    public void Remove(string sessionId)
    {
        if (string.IsNullOrEmpty(sessionId))
            return;

        Sessions.Delete(sessionId);
    }

    private static SessionInfo ToInfo(BsonDocument document)
    {
        foreach (var text in TextsNeverNull)
        {
            if (document[text].IsNull)
                document[text] = string.Empty;
        }

        var session = Mapper.ToObject<SessionInfo>(document);
        if (AccountSecret.TryRead(session.DecryptionKey, out var key))
            session.DecryptionKey = key;
        else
            session.IsKeyLost = true;
        return session;
    }

    private static BsonMapper CreateMapper()
    {
        var mapper = new BsonMapper();
        mapper.Entity<SessionInfo>()
            .Id(session => session.SessionId, autoId: false)
            .Ignore(session => session.DisplayName)
            .Ignore(session => session.IsKeyLost);
        return mapper;
    }

    private static IEnumerable<string> SessionTextsNeverNull()
    {
        var nullability = new NullabilityInfoContext();
        return typeof(SessionInfo).GetProperties()
            .Where(property => property.PropertyType == typeof(string) && property.CanWrite && property.Name != nameof(SessionInfo.SessionId))
            .Where(property => nullability.Create(property).ReadState == NullabilityState.NotNull)
            .Select(property => property.Name);
    }
}
