using MultiMessengerAnalytics.Domain.Models;

namespace MultiMessengerAnalytics.Domain.DataAnalysis.Channel;

/// <summary>Whose post it is: the profile that signed it, else the name under it, else the channel's own. Kind is part of
/// the key so a classic signature can never merge with a peer id or the pseudo-author.</summary>
public readonly record struct PostAttribution
{
    public const string ChannelPseudoAuthorName = "Channel";

    private const string SignatureIdPrefix = "signature:";

    private PostAttribution(AttributionKind kind, string key)
    {
        Kind = kind;
        Key = key;
    }

    public AttributionKind Kind { get; }

    /// <summary>Peer id, else the classic signature — a display name, so two same-named admins fold into one.</summary>
    public string Key { get; }

    /// <summary>Both parts in one string, for a list of ids; a profile, like any sender of a chat, goes by its own id.</summary>
    public string Id => Kind switch
    {
        AttributionKind.Peer => Key,
        AttributionKind.Signature => SignatureIdPrefix + Key,
        _ => string.Empty,
    };

    public static PostAttribution Of(Message message)
    {
        if (message.IsAuthored)
            return new PostAttribution(AttributionKind.Peer, message.FromId);

        return string.IsNullOrEmpty(message.PostAuthor)
            ? new PostAttribution(AttributionKind.Unsigned, ChannelPseudoAuthorName)
            : new PostAttribution(AttributionKind.Signature, message.PostAuthor);
    }
}

public enum AttributionKind
{
    Peer,
    Signature,
    Unsigned,
}
