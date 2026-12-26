namespace MultiMessengerAnalytics.Infrastructure.Auth.Services;

/// <summary>Web host: the browser keeps the token in a cookie.</summary>
public sealed class NullAuthTokenStore : IAuthTokenStore
{
    public Task StoreToken(string jwt) => Task.CompletedTask;
    public Task ClearToken() => Task.CompletedTask;
    public Task<string?> GetToken() => Task.FromResult<string?>(null);
}
