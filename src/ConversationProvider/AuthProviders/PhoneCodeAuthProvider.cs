namespace MultiMessengerAnalytics.ConversationProvider.AuthProviders;

public record PhoneCodeAuthProvider(string Phone) : IAuthProvider
{
    public string? Code { get; set; }

    public CodeDelivery? Delivery { get; init; }
}
