using LiteDB;

using MultiMessengerAnalytics.Infrastructure.Auth.Services;

namespace MultiMessengerAnalytics.Infrastructure.DAL.Auth;

public sealed class LiteDbAuthTokenStore(LiteDatabase sharedDb) : IAuthTokenStore
{
    private const string CollectionName = "auth_tokens";
    private const string TokenId = "current";

    // Mapped whole before any store uses it: LiteDB shows a type's map to other threads while it still fills it, and a record
    // read or written through a half-filled one is empty.
    static LiteDbAuthTokenStore() => BsonMapper.Global.Entity<TokenRecord>();

    private ILiteCollection<TokenRecord> Tokens => sharedDb.GetCollection<TokenRecord>(CollectionName);

    public Task StoreToken(string jwt)
    {
        // The token carries the session's key.
        Tokens.Upsert(new TokenRecord { Id = TokenId, Jwt = AccountSecret.Protect(jwt) });
        return Task.CompletedTask;
    }

    public Task ClearToken()
    {
        Tokens.Delete(TokenId);
        return Task.CompletedTask;
    }

    public Task<string?> GetToken() =>
        Task.FromResult(Tokens.FindById(TokenId) is { } record && AccountSecret.TryRead(record.Jwt, out var jwt) ? jwt : null);

    private sealed class TokenRecord
    {
        [BsonId]
        public string Id { get; set; } = string.Empty;

        public string Jwt { get; set; } = string.Empty;
    }
}
