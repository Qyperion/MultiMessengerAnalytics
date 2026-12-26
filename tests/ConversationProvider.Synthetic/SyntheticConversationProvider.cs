namespace MultiMessengerAnalytics.ConversationProvider.Synthetic;

/// <summary>A live messenger made up for the browser tests: every capability, every kind of data, and scenarios that
/// break it on purpose. No product host loads it.</summary>
public class SyntheticConversationProvider : ConversationProviderBase<SyntheticConversationProviderInfo, SyntheticProviderFactory>;
