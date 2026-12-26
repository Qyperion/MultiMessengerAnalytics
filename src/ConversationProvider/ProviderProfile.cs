using MultiMessengerAnalytics.ConversationProvider.Models.Utility;

using System.Collections.Frozen;

namespace MultiMessengerAnalytics.ConversationProvider;

/// <summary>What sets a provider apart, listed in one place: what it can be asked for, what its messages carry and how
/// a note about what it lacks names it. Each kind is named outright, so a kind added to a catalog is missing from every
/// provider until one lists it.</summary>
public sealed class ProviderProfile
{
    /// <summary>A refinement says more about data its base already tells, so it is never listed without the base.</summary>
    public static IReadOnlyDictionary<ProviderData, ProviderData> Refinements { get; } = new Dictionary<ProviderData, ProviderData>
    {
        [ProviderData.EditDates] = ProviderData.Edits,
        [ProviderData.ExactEdits] = ProviderData.EditDates,
        [ProviderData.ForwardDates] = ProviderData.Forwards,
        [ProviderData.ForwardSources] = ProviderData.Forwards,
        [ProviderData.RosterJoins] = ProviderData.Roster,
        [ProviderData.CallKinds] = ProviderData.Calls,
        [ProviderData.DeclinedCalls] = ProviderData.Calls,
        [ProviderData.CallDurations] = ProviderData.Calls,
    };

    public ProviderProfile(
        string sourceName,
        ProviderCapabilities capabilities,
        ProviderData data,
        IEnumerable<DtoMediaType> mediaTypes,
        ConversationKinds conversationKinds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceName);

        foreach (var (refinement, basis) in Refinements)
            if (data.HasFlag(refinement) && !data.HasFlag(basis))
                throw new ArgumentException($"{refinement} refines {basis} and cannot be listed without it.", nameof(data));

        SourceName = sourceName;
        Capabilities = capabilities;
        Data = data;
        MediaTypes = mediaTypes.ToHashSet();
        ConversationKinds = conversationKinds;
    }

    /// <summary>Starts the sentence about data this provider lacks: "A Telegram Desktop export".</summary>
    public string SourceName { get; }

    public ProviderCapabilities Capabilities { get; }

    /// <summary>What a chat of the provider can carry. Where its chats differ by where each came from, each lists its
    /// own (<see cref="DataOf"/>) and this is the most any of them tells: what a page with no chat of its own asks.</summary>
    public ProviderData Data { get; }

    /// <summary>What one chat's messages carry: what it lists, never beyond <see cref="Data"/>; all of it for a chat that
    /// lists nothing of its own.</summary>
    public ProviderData DataOf(ProviderData? chatData) => (chatData ?? Data) & Data;

    /// <summary>The media its messages can hold. A type not listed is shown nowhere, one listed stays even at zero.</summary>
    public IReadOnlySet<DtoMediaType> MediaTypes { get; }

    public ConversationKinds ConversationKinds { get; }

    /// <summary>Stands in for a messenger's name where none is known yet.</summary>
    public const string UnnamedMessenger = "messenger";

    /// <summary>How sentences about the account and its messages name the messenger: "Telegram".</summary>
    public string MessengerName { get; init; } = UnnamedMessenger;

    public const string DefaultOwnChatName = "Saved Messages";

    /// <summary>What the messenger's chat with oneself is called.</summary>
    public string OwnChatName { get; init; } = DefaultOwnChatName;

    /// <summary>The ids of the private chats in which the messenger itself writes to the account — sign-in codes,
    /// notices: no person stands behind them.</summary>
    public IReadOnlySet<string> ServiceAccountIds { get; init; } = FrozenSet<string>.Empty;

    /// <summary>Stands in for <see cref="CustomReactionEmoji"/> where the provider is not known yet.</summary>
    public const string UnnamedCustomReactionEmoji = "custom emoji";

    /// <summary>What a hint calls the emoji of the messenger's own that a reaction can use; null when it has none, and
    /// then nothing is said about them.</summary>
    public string? CustomReactionEmoji { get; init; }

    /// <summary>What keeps some reactions from naming who left them, to continue a sentence; null when each of them
    /// names its author.</summary>
    public string? UnattributedReactions { get; init; }

    /// <summary>The whole sentence for a kind of data the provider lacks for a reason of its own, in place of the
    /// general one.</summary>
    public IReadOnlyDictionary<ProviderData, string> OwnNotes { get; init; } = new Dictionary<ProviderData, string>();
}
