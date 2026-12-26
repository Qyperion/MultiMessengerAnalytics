namespace MultiMessengerAnalytics.Hosting.Exceptions;

public class ConversationProviderNotFoundException : Exception
{
    public ConversationProviderNotFoundException(string conversationProviderName) : base($"Conversation Provider '{conversationProviderName}' not found!")
    {
    }
}
