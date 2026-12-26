namespace MultiMessengerAnalytics.ConversationProvider;

/// <summary>What a provider can be asked for. What its messages carry is <see cref="ProviderData"/>.</summary>
[Flags]
public enum ProviderCapabilities
{
    None = 0,

    /// <summary>History arrives over the network, so keeping it on disk saves the next load.</summary>
    RemoteHistory = 1 << 0,

    /// <summary>New messages and chats can appear after the list was read.</summary>
    LiveUpdates = 1 << 1,

    /// <summary>People, groups and channels have their own avatars.</summary>
    Photos = 1 << 2,

    /// <summary>Who left a reaction can be asked message by message.</summary>
    ReactorLookup = 1 << 3,

    /// <summary>A sticker's picture and the title of its pack can be asked for.</summary>
    StickerPictures = 1 << 4,

    /// <summary>A small picture of a message's photo, video, GIF or round video can be asked for.</summary>
    MediaPictures = 1 << 5,

    /// <summary>The author of a message can be asked for by that message, also one the member list no longer holds.</summary>
    AuthorLookup = 1 << 6,
}
