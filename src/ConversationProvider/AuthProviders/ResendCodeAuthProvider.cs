namespace MultiMessengerAnalytics.ConversationProvider.AuthProviders;

public record ResendCodeAuthProvider(string Phone) : IAuthProvider;
