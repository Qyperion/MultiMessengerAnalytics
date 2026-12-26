namespace MultiMessengerAnalytics.Hosting.Settings;

public class ConversationProvidersSettings
{
    public IReadOnlyCollection<string> EnabledConversationProviders { get; set; } = [];
}
