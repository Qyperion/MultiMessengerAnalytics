using MultiMessengerAnalytics.Application.Models.Circuit;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Constants;

using System.Globalization;

namespace MultiMessengerAnalytics.Application.Services;

/// <summary>Small pictures of messages' photos, videos, GIFs and round videos.</summary>
public sealed class MediaPreviews(ScopedAppState appState)
{
    private readonly MessagePictures<MessagePlace> _pictures = new(
        appState,
        CacheConstants.MediaPreviewsStoreName,
        place => string.Create(CultureInfo.InvariantCulture, $"{place.Kind}:{place.ConversationId}:{place.MessageId}"),
        place => $"the media of message {place.MessageId}",
        (provider, peer, messageId) => provider.GetMediaPreview(peer, messageId));

    public bool IsOffered => appState.Services.Has(ProviderCapabilities.MediaPictures);

    /// <summary>The picture as a data URI.</summary>
    public Task<string?> PictureOf(MessagePlace place) =>
        IsOffered ? _pictures.Of(place, place) : Task.FromResult<string?>(null);
}
