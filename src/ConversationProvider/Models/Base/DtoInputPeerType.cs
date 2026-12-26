namespace MultiMessengerAnalytics.ConversationProvider.Models.Base;

public enum DtoInputPeerType
{
    User,
    Chat,

    /// <summary>A group addressed the way a channel is, with an access hash.</summary>
    Supergroup,
    Channel,
}
