namespace MultiMessengerAnalytics.ConversationProvider.Models.Base;

public record DtoInputPeer
{
    /// <summary><see langword="null"/> only for a not-yet-resolved private peer whose recipient is missing.</summary>
    public string? Id { get; set; }
    public DtoInputPeerType PeerType { get; set; }

    /// <summary><see langword="null"/> for a <see cref="DtoInputPeerType.Chat"/> (it needs none) or an unresolved peer.</summary>
    public string? AccessHash { get; set; }
}
