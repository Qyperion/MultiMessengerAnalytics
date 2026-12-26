using MultiMessengerAnalytics.Infrastructure.Auth.Services;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

internal sealed class RecordingAuthTokenStore : IAuthTokenStore
{
    public string? Token { get; set; }
    public bool Cleared { get; private set; }

    public Task StoreToken(string token)
    {
        Token = token;
        return Task.CompletedTask;
    }

    public Task ClearToken()
    {
        Token = null;
        Cleared = true;
        return Task.CompletedTask;
    }

    public Task<string?> GetToken() => Task.FromResult(Token);
}
