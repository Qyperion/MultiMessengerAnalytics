using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.Infrastructure.DAL.Caching.Services;

using System.Collections.Frozen;

namespace MultiMessengerAnalytics.Application.Models.Circuit;

/// <summary>Null until <c>MainLayout</c> fills them after sign-in. WorkflowCore resolves steps outside the circuit
/// scope, so steps get these through workflow <c>Data</c>, not injection.</summary>
public class CircuitServices
{
    public IDataProvider? DataProvider { get; set; }
    public ICacheService? CacheService { get; set; }

    /// <summary>When an imported session's messages end, as its session record keeps it; null for a live session.</summary>
    public DateTime? DataEndsAtUtc { get; set; }

    /// <summary>An imported session whose chats come one to a file, each exported on a day of its own (its way of import
    /// takes several files): a chat's data ends with its own file, not with <see cref="DataEndsAtUtc"/>.</summary>
    public bool ChatsEndApart { get; set; }

    /// <summary>Set once a load failed because the messenger ended the session: every later call fails the same way, so
    /// the pages lead to sign-in instead of offering another try, and a Global run stops.</summary>
    public bool SessionEnded { get; set; }

    /// <summary>True until the provider is set, so a page never flashes a "not available" note before sign-in
    /// completes.</summary>
    public bool Has(ProviderCapabilities capabilities) =>
        DataProvider is not { } provider || provider.Profile.Capabilities.HasFlag(capabilities);

    /// <inheritdoc cref="Has"/>
    public bool Tells(ProviderData data) =>
        DataProvider is not { } provider || provider.Profile.Data.HasFlag(data);

    public string MessengerName => DataProvider?.Profile.MessengerName ?? ProviderProfile.UnnamedMessenger;

    public string OwnChatName => DataProvider?.Profile.OwnChatName ?? ProviderProfile.DefaultOwnChatName;

    /// <summary>Empty until the provider is set.</summary>
    public IReadOnlySet<string> ServiceAccountIds => DataProvider?.Profile.ServiceAccountIds ?? FrozenSet<string>.Empty;

    public string? CustomReactionEmoji =>
        DataProvider is { } provider ? provider.Profile.CustomReactionEmoji : ProviderProfile.UnnamedCustomReactionEmoji;

    /// <inheritdoc cref="Has"/>
    public bool Offers(ConversationKinds kinds) =>
        DataProvider is not { } provider || provider.Profile.ConversationKinds.HasFlag(kinds);

    /// <summary>What <see cref="Tells"/> answers: the most any chat of the session carries.</summary>
    public SourceData KnownData => DataProvider is { } provider ? provider.Profile.Data.ToDomain() : SourceData.All;

    /// <summary>What one chat carries: the set its analysis is built under.</summary>
    /// <param name="chatData">What the chat lists of its own; null for one that lists nothing.</param>
    public SourceData KnownDataOf(ProviderData? chatData) =>
        DataProvider is { } provider ? provider.Profile.DataOf(chatData).ToDomain() : SourceData.All;

    /// <summary>The media types every analysis of the session is built under.</summary>
    public MediaTypeSet MediaTypes => DataProvider is { } provider ? provider.Profile.MediaTypes.ToDomain() : MediaTypeSet.Attachments;
}
