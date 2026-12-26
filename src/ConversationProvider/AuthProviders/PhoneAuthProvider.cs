namespace MultiMessengerAnalytics.ConversationProvider.AuthProviders;

/// <summary><paramref name="Phone"/> is null on the marker instance that only asks for a phone number.</summary>
public record PhoneAuthProvider(string? Phone) : IAuthProvider;
