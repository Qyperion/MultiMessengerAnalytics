namespace MultiMessengerAnalytics.ConversationProvider.AuthProviders;

public record PasswordAuthProvider(string Phone) : IAuthProvider
{
    /// <summary>Null on the marker instance that only signals a password is required.</summary>
    public string? Password { get; set; }

    public string? Hint { get; init; }
}
