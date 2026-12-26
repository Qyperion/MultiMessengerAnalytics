using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.ConversationProvider;

namespace MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

/// <summary>The catalogs have no "everything" of their own: a provider names each kind outright.</summary>
internal static class ProviderSets
{
    /// <summary>How <see cref="FakeDataProvider"/> is named in a note about what it lacks.</summary>
    public const string SourceName = "A test source";

    public static ProviderCapabilities AllCapabilities { get; } =
        Enum.GetValues<ProviderCapabilities>().Aggregate((all, one) => all | one);

    public static ProviderData AllData { get; } = Enum.GetValues<ProviderData>().Aggregate((all, one) => all | one);

    public static ConversationKinds AllConversationKinds { get; } =
        Enum.GetValues<ConversationKinds>().Aggregate((all, one) => all | one);

    /// <summary>The note a tab shows in a circuit signed in with <see cref="FakeDataProvider"/>.</summary>
    public static string NoteFor(ProviderData kind) =>
        MissingDataNotes.For(kind, new ProviderProfile(SourceName, ProviderCapabilities.None, ProviderData.None, ProviderMediaTypes.Attachments, AllConversationKinds));
}
