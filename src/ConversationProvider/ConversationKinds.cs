namespace MultiMessengerAnalytics.ConversationProvider;

/// <summary>The kinds of conversation a messenger has at all. A kind it does not list gets no menu item, card or list,
/// while one it lists keeps them even when the account has none of it.</summary>
[Flags]
public enum ConversationKinds
{
    None = 0,
    Private = 1 << 0,
    Bots = 1 << 1,
    Groups = 1 << 2,
    Channels = 1 << 3,
}
