namespace MultiMessengerAnalytics.Infrastructure.Auth.Services;

public interface IAuthTokenStore
{
    Task StoreToken(string jwt);
    Task ClearToken();
    /// <summary>Always null on the browser-cookie host.</summary>
    Task<string?> GetToken();
}
