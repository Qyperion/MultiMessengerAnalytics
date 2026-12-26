namespace MultiMessengerAnalytics.ConversationProvider.Synthetic;

public class SyntheticConversationProviderInfo() : ConversationProviderInfoBase(
    Name, MessengerDisplayName, imageFileName: null, "Phone number and the code it sends. A made-up messenger the browser tests sign in to.")
{
    /// <summary>Made up, so no page that names it can be taken for a real messenger.</summary>
    public const string MessengerDisplayName = "Lumen";

    // Stored in each session as its provider, so the value never changes.
    public const string Name = "Lumen";
}
