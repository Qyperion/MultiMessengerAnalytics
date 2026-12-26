using AwesomeAssertions;

using MultiMessengerAnalytics.Application.Models;
using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.Instagram;
using MultiMessengerAnalytics.ConversationProvider.Telegram;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.UnitTests.ConversationProvider.Telegram;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.Application.Models;

public class MissingDataNotesTests
{
    private static readonly ProviderProfile Plain = new("A plain file", ProviderCapabilities.None, ProviderData.None, ProviderMediaTypes.Attachments, ConversationKinds.Private);

    public static TheoryData<ProviderData> Kinds => [.. Enum.GetValues<ProviderData>().Where(kind => kind != ProviderData.None)];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void EveryKindOfData_HasASentenceThatStartsWithTheSourceAndReadsAsOne(ProviderData kind)
    {
        // Act
        var note = MissingDataNotes.For(kind, Plain);

        // Assert
        note.Should().StartWith("A plain file ").And.EndWith(".");
        ShouldReadAsASentence(note);
    }

    [Fact]
    public void EveryKindOfData_HasASentenceOfItsOwn() =>
        Kinds.Select(row => MissingDataNotes.For(row.Data, Plain)).Should().OnlyHaveUniqueItems();

    [Fact]
    public void JoinDates_AreToldApart_OnlyWhereTheMemberListIsThere()
    {
        // Act
        var withoutList = MissingDataNotes.For(ProviderData.Roster | ProviderData.RosterJoins, Plain);
        var withoutJoins = MissingDataNotes.For(ProviderData.RosterJoins, Plain);

        // Assert
        withoutList.Should().Be(MissingDataNotes.For(ProviderData.Roster, Plain), "a missing list already says it has no join dates");
        withoutJoins.Should().Be("A plain file has no join dates or inviters of the members, so those are left out.");
    }

    [Theory]
    [InlineData(ProviderData.PostCounters,
        "A Telegram Desktop export has no views, forwards, comments or subscriber count, so what is built on them is left out.")]
    [InlineData(ProviderData.ForwardDates,
        "A Telegram Desktop export has no original date of a forwarded message, so how old the forwards were is left out.")]
    [InlineData(ProviderData.CallKinds,
        "A Telegram Desktop export does not tell audio and video calls apart, so the split between them is left out.")]
    [InlineData(ProviderData.Albums,
        "A Telegram Desktop export has no album ids, so albums are left out and every photo of one counts on its own.")]
    [InlineData(ProviderData.ExactEdits,
        "A Telegram Desktop export moves a message's edit time when someone reacts to it, so an edit of a message with "
        + "reactions counts only when it came after the last reaction: the numbers are a lower bound.")]
    [InlineData(ProviderData.Roster,
        "A Telegram Desktop export has no member list, so only those who wrote or acted in the chat are counted, "
        + "without join dates, inviters or ranks.")]
    public async Task TheTelegramExport_SaysOfWhatItLacks(ProviderData kind, string expected)
    {
        // Arrange
        var export = await ExportProfileAsync();

        // Act & Assert
        export.Data.Should().NotHaveFlag(kind);
        MissingDataNotes.For(kind, export).Should().Be(expected);
    }

    [Fact]
    public void AProvidersOwnSentence_ReplacesTheGeneralOne_ForThatKindOnly()
    {
        // Arrange
        var profile = new ProviderProfile("A plain file", ProviderCapabilities.None, ProviderData.None, ProviderMediaTypes.Attachments, ConversationKinds.Private)
        {
            OwnNotes = new Dictionary<ProviderData, string> { [ProviderData.Albums] = "A plain file keeps one photo to a message." },
        };

        // Act & Assert
        MissingDataNotes.For(ProviderData.Albums, profile).Should().Be("A plain file keeps one photo to a message.");
        MissingDataNotes.For(ProviderData.Roster, profile).Should().Be(MissingDataNotes.For(ProviderData.Roster, Plain));
    }

    [Theory]
    [InlineData(ProviderData.Edits | ProviderData.Forwards,
        "A plain file does not tell which messages were edited or forwarded, so what is built on them is left out.")]
    [InlineData(ProviderData.Edits | ProviderData.Forwards | ProviderData.ReplyLinks,
        "A plain file does not tell which messages were edited or forwarded, or which message a reply answers, so what is built on them is left out.")]
    [InlineData(ProviderData.Roster | ProviderData.MemberEvents,
        "A plain file has no member list, and does not tell who joined and who left a group, so what is built on them is left out.")]
    [InlineData(ProviderData.Roster | ProviderData.ReplyLinks | ProviderData.MemberEvents,
        "A plain file has no member list, and does not tell which message a reply answers or who joined and who left a group, so what is built on them is left out.")]
    [InlineData(ProviderData.ReplyLinks | ProviderData.Reactions,
        "A plain file does not tell which message a reply answers, and has no reactions, so what is built on them is left out.")]
    [InlineData(ProviderData.Edits | ProviderData.Forwards | ProviderData.ReplyLinks | ProviderData.Reactions,
        "A plain file does not tell which messages were edited or forwarded, or which message a reply answers, and has no reactions, so what is built on them is left out.")]
    public void SeveralKindsOfData_ShareOneSentence(ProviderData kinds, string expected) =>
        MissingDataNotes.For(kinds, Plain).Should().Be(expected);

    [Fact]
    public void AScopeWhereSomeChatsTellLess_SaysApartWhatTheProviderNeverTells()
    {
        // Act
        var note = MissingDataNotes.For(
            ProviderData.Calls | ProviderData.MediaDetails | ProviderData.Reactions, ProviderData.Edits | ProviderData.Forwards,
            Plain, MissingDataNotes.SomeChatsSource);

        // Assert
        note.Should().Be("A plain file has no calls, no file sizes or lengths of voice messages and no reactions. "
            + "At least one chat export in this scope does not tell which messages were edited or forwarded, so what is built on them is left out.");
        ShouldReadAsASentence(note);
    }

    [Fact]
    public void AScopeWhereSomeChatsTellLess_KeepsOneSentence_WhenOnlyOnePartIsMissing()
    {
        // Act
        var narrowedOnly = MissingDataNotes.For(ProviderData.None, ProviderData.Edits, Plain, MissingDataNotes.SomeChatsSource);
        var providerOnly = MissingDataNotes.For(ProviderData.Reactions, ProviderData.None, Plain, MissingDataNotes.SomeChatsSource);

        // Assert
        narrowedOnly.Should().Be(MissingDataNotes.For(ProviderData.Edits, Plain, MissingDataNotes.SomeChatsSource));
        providerOnly.Should().Be(MissingDataNotes.For(ProviderData.Reactions, Plain));
    }

    [Fact]
    public void AScopeWhereSomeChatsTellLess_SaysARefinementOnlyWithItsBase()
    {
        // Act
        var note = MissingDataNotes.For(ProviderData.Calls, ProviderData.CallDurations | ProviderData.Edits, Plain, MissingDataNotes.SomeChatsSource);

        // Assert
        note.Should().Be("A plain file has no calls. At least one chat export in this scope does not tell which messages were edited, so what is built on them is left out.");
    }

    [Fact]
    public void AProvidersOwnSentence_FollowsTheSentenceAboutTheRest()
    {
        // Arrange
        var profile = new ProviderProfile("A plain file", ProviderCapabilities.None, ProviderData.None, ProviderMediaTypes.Attachments, ConversationKinds.Private)
        {
            OwnNotes = new Dictionary<ProviderData, string> { [ProviderData.Albums] = "A plain file keeps one photo to a message." },
        };

        // Act
        var note = MissingDataNotes.For(ProviderData.Albums | ProviderData.Edits, profile);

        // Assert
        note.Should().Be(MissingDataNotes.For(ProviderData.Edits, Plain) + " A plain file keeps one photo to a message.");
    }

    [Fact]
    public void ANoteAboutNothing_IsAMistakeOfTheCaller()
    {
        // Act
        var act = () => MissingDataNotes.For(ProviderData.None, Plain);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void BeforeTheProviderIsSet_TheSentenceStillNamesASource() =>
        MissingDataNotes.For(ProviderData.Albums, profile: null).Should().StartWith("This source has no album ids");

    [Fact]
    public async Task AProvidersOwnSentences_AreOnlyAboutWhatItLacks_AndReadAsSentences()
    {
        // Arrange
        using var telegram = new TelegramDataProvider(new FakeTelegramApiClient());
        ProviderProfile[] profiles = [telegram.Profile, await ExportProfileAsync()];

        // Act & Assert
        foreach (var profile in profiles)
        {
            foreach (var (kind, note) in profile.OwnNotes)
            {
                profile.Data.Should().NotHaveFlag(kind, "a sentence about data the provider tells is never shown");
                note.Should().StartWith(profile.SourceName + " ").And.EndWith(".");
                ShouldReadAsASentence(note);
            }
        }
    }

    [Fact]
    public async Task TheInstagramExport_SaysWhatItsForwardsAre()
    {
        // Arrange
        var profile = (await FileImports.OpenAsync(new InstagramDataProvider(new RecordingConversationProviderCache()))).Profile;

        // Act
        var note = MissingDataNotes.For(ProviderData.ForwardDates, profile);

        // Assert
        profile.Data.Should().NotHaveFlag(ProviderData.ForwardDates);
        note.Should().Be("In an Instagram export a forward is a reel or a post someone sent on. When it was first published is not known, so how old the forwards were is left out.");
        ShouldReadAsASentence(note);
    }

    private static void ShouldReadAsASentence(string note) =>
        note.Should().NotContain("...").And.NotContain("\"").And.NotContain("  ").And.NotContain(" ,").And.NotContain("..");

    private static async Task<ProviderProfile> ExportProfileAsync() =>
        (await FileImports.OpenAsync(new TelegramExportDataProvider(new RecordingConversationProviderCache()))).Profile;
}
