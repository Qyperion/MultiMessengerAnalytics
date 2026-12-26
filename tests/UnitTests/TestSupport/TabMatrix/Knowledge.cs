using MultiMessengerAnalytics.Application.Extensions;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Messenger;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.Signal;
using MultiMessengerAnalytics.ConversationProvider.Telegram;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.ConversationProvider.WhatsApp;
using MultiMessengerAnalytics.Domain.DataAnalysis;
using MultiMessengerAnalytics.Domain.Models;
using MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TabMatrix;

/// <summary>What an analysis is told its source carries, and what the session's provider says of itself.</summary>
/// <param name="LeftOut">The one kind everything else is told without; none for a profile, nothing and everything.</param>
internal sealed record Knowledge(string Name, ProviderProfile Profile, ProviderData? LeftOut = null)
{
    public SourceData KnownData => Profile.Data.ToDomain();

    public MediaTypeSet MediaTypes => Profile.MediaTypes.ToDomain();

    public bool Tells(SourceData kind) => KnownData.HasFlag(kind);

    public bool IsExtreme => Name is Knowledges.Nothing or Knowledges.Everything;

    /// <summary>A provider's profile applies only to the kinds of conversation it offers: no page of another kind is
    /// ever shown under it. Nor is a channel shown under a source without reactions: every source with channels tells
    /// them, as the provider description tests hold, and a channel's pages count on it.</summary>
    public bool Offers(ConversationKinds kind) =>
        Profile.ConversationKinds.HasFlag(kind)
        && (kind != ConversationKinds.Channels || Profile.Data.HasFlag(ProviderData.Reactions));

    /// <summary>A provider that describes itself as this profile does.</summary>
    public FakeDataProvider Provider() => new()
    {
        SourceName = Profile.SourceName,
        Capabilities = Profile.Capabilities,
        Data = Profile.Data,
        MediaTypes = Profile.MediaTypes,
        ConversationKinds = Profile.ConversationKinds,
        UnattributedReactions = Profile.UnattributedReactions,
        CustomReactionEmoji = Profile.CustomReactionEmoji,
        MessengerName = Profile.MessengerName,
        ServiceAccountIds = Profile.ServiceAccountIds,
    };

    public override string ToString() => Name;
}

/// <summary>Every source an analysis can be told of: each provider's profile, nothing, everything, and everything but
/// one kind of data — with the kinds that refine it, as a refinement never comes without its base.</summary>
internal static class Knowledges
{
    public const string Nothing = "Nothing";
    public const string Everything = "Everything";

    private const string EverythingBut = "Everything but ";

    private static readonly IReadOnlySet<DtoMediaType> EveryMediaType =
        Enum.GetValues<DtoMediaType>().Where(type => type != DtoMediaType.None).ToHashSet();

    public static IReadOnlyList<Knowledge> Profiles { get; } =
    [
        .. new ProviderProfile[]
        {
            new TelegramDataProvider(new FakeTelegramApiClient()).Profile,
            new TelegramExportDataProvider(new RecordingConversationProviderCache()).Profile,
            new InstagramDataProvider(new RecordingConversationProviderCache()).Profile,
            new MessengerDataProvider(new RecordingConversationProviderCache()).Profile,
            new SignalDataProvider(new RecordingConversationProviderCache()).Profile,
            new WhatsAppDataProvider(new RecordingConversationProviderCache()).Profile,
        }.Select(profile => new Knowledge(profile.SourceName, profile)),
    ];

    /// <summary>The name of the demo's source: its account is a Telegram export.</summary>
    public static string OfTheDemo { get; } = new TelegramExportDataProvider(new RecordingConversationProviderCache()).Profile.SourceName;

    /// <summary>A source that tells nothing beyond text, author and time, and has no media at all.</summary>
    public static Knowledge None { get; } = new(Nothing, Of(ProviderCapabilities.None, ProviderData.None, new HashSet<DtoMediaType>()));

    public static Knowledge All { get; } = new(Everything, Of(ProviderSets.AllCapabilities, ProviderSets.AllData, EveryMediaType));

    /// <summary>Everything but each kind in turn.</summary>
    public static IReadOnlyList<Knowledge> AllButOne { get; } =
    [
        .. Enum.GetValues<ProviderData>()
            .Where(kind => kind != ProviderData.None && ProviderSets.AllData.HasFlag(kind) && IsSingleKind(kind))
            .Select(kind => new Knowledge(
                EverythingBut + kind, Of(ProviderSets.AllCapabilities, ProviderSets.AllData & ~WithRefinements(kind), EveryMediaType), kind)),
    ];

    /// <summary>Each provider's profile, nothing and everything.</summary>
    public static IReadOnlyList<Knowledge> Whole { get; } = [.. Profiles, None, All];

    public static IReadOnlyList<Knowledge> Every { get; } = [.. Whole, .. AllButOne];

    public static Knowledge Named(string name) => Every.Single(knowledge => knowledge.Name == name);

    /// <summary>The names of those that may describe a session showing a conversation of the kind.</summary>
    public static TheoryData<string> NamesFor(ConversationKinds kind, IEnumerable<Knowledge> knowledges) =>
        [.. knowledges.Where(knowledge => knowledge.Offers(kind)).Select(knowledge => knowledge.Name)];

    /// <summary>The kind and every kind that refines it, however indirectly.</summary>
    public static ProviderData WithRefinements(ProviderData kind)
    {
        var closed = kind;
        bool grew;
        do
        {
            var before = closed;
            foreach (var (refinement, basis) in ProviderProfile.Refinements)
                if ((closed & basis) != ProviderData.None)
                    closed |= refinement;

            grew = closed != before;
        }
        while (grew);

        return closed;
    }

    private static bool IsSingleKind(ProviderData kind) => ((long)kind & ((long)kind - 1)) == 0;

    private static ProviderProfile Of(ProviderCapabilities capabilities, ProviderData data, IReadOnlySet<DtoMediaType> mediaTypes) =>
        new(ProviderSets.SourceName, capabilities, data, mediaTypes, ProviderSets.AllConversationKinds);
}
