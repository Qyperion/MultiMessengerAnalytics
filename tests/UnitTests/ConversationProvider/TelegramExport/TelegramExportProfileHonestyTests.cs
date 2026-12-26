using AwesomeAssertions;

using MultiMessengerAnalytics.ConversationProvider;
using MultiMessengerAnalytics.ConversationProvider.AuthProviders;
using MultiMessengerAnalytics.ConversationProvider.Models.Base;
using MultiMessengerAnalytics.ConversationProvider.Models.Utility;
using MultiMessengerAnalytics.ConversationProvider.TelegramExport;
using MultiMessengerAnalytics.UnitTests.TestSupport;
using MultiMessengerAnalytics.UnitTests.TestSupport.MockData;
using MultiMessengerAnalytics.UnitTests.TestSupport.TestDoubles;

using System.Globalization;

using Xunit;

namespace MultiMessengerAnalytics.UnitTests.ConversationProvider.TelegramExport;

public class TelegramExportProfileHonestyTests
{
    private const long TeamId = 3003;

    // One example of each kind an export holds, and of what tempts a reader to make up the kinds it does not hold: a
    // call, two photos sent together, a channel post.
    private static readonly string EveryKindOfMessage = TelegramExportJson.Full(string.Join(",",
        TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner",
            TelegramExportJson.Message(1, TelegramExportJson.OwnerId, "Olive Owner", TelegramExportJson.Text("hello")),
            TelegramExportJson.Service(2, "phone_call", TelegramExportJson.PartnerId, "Pat Partner", "\"discard_reason\": \"hangup\", \"duration_seconds\": 59"),
            TelegramExportJson.Service(3, "phone_call", TelegramExportJson.OwnerId, "Olive Owner", "\"discard_reason\": \"busy\"")),
        TelegramExportJson.Chat("private_group", TeamId, "Team",
            TelegramExportJson.Message(8, TelegramExportJson.PartnerId, "Pat Partner", """
                "poll": { "question": "Tonight?", "closed": false, "total_voters": 1, "answers": [ { "text": "Yes", "voters": 1, "chosen": true } ] }
                """),
            TelegramExportJson.Message(9, TelegramExportJson.OwnerId, "Olive Owner", "\"via_bot\": \"@gif\", " + TelegramExportJson.Text("found it")),
            TelegramExportJson.Message(10, TelegramExportJson.OwnerId, "Olive Owner", """
                "text": [ { "type": "bold", "text": "see " }, { "type": "link", "text": "https://example.org" } ],
                "text_entities": [ { "type": "bold", "text": "see " }, { "type": "link", "text": "https://example.org" } ]
                """),
            TelegramExportJson.Message(11, TelegramExportJson.PartnerId, "Pat Partner",
                "\"reply_to_message_id\": 10, \"reactions\": [ { \"type\": \"emoji\", \"count\": 1, \"emoji\": \"👍\" } ], " + TelegramExportJson.Text("seen")),
            TelegramExportJson.Message(12, TelegramExportJson.OwnerId, "Olive Owner",
                "\"edited\": \"2024-01-01T12:00:00\", \"edited_unixtime\": \"1704110400\", " + TelegramExportJson.Text("fixed")),
            TelegramExportJson.Message(13, TelegramExportJson.PartnerId, "Pat Partner",
                "\"forwarded_from\": \"Fay Source\", \"forwarded_from_id\": \"user31\", " + TelegramExportJson.Text("passed on")),
            TelegramExportJson.Message(14, TelegramExportJson.OwnerId, "Olive Owner", "\"photo\": \"(File not included.)\", \"photo_file_size\": 137775"),
            TelegramExportJson.Message(15, TelegramExportJson.OwnerId, "Olive Owner", "\"photo\": \"(File not included.)\", \"photo_file_size\": 137776"),
            TelegramExportJson.Service(16, "invite_members", TelegramExportJson.OwnerId, "Olive Owner", "\"members\": [ \"Pat Partner\" ]")),
        TelegramExportJson.Chat("public_channel", 4004, "Daily News", TelegramExportJson.Post(20, 4004))));

    [Fact]
    public async Task TheMessagesOfAnExport_CarryExactlyTheKindsItsProviderLists()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var profile = (await OpenAsync()).Profile;

        // Act
        await TelegramExportReader.ReadAsync(TelegramExportJson.Stream(EveryKindOfMessage), sink, progress: null, TestContext.Current.CancellationToken);
        List<DtoMessage> messages = [.. sink.Started.SelectMany(conversation => conversation.Messages)];

        // Assert
        messages.Should().Contain(message => message.Call.Type != DtoCallType.None, "the file holds a call");
        messages.Should().Contain(message => message.IsPost, "the file holds a channel post");
        messages.Count(message => message.Media.Type == DtoMediaType.Photo).Should().Be(2, "the file holds two photos sent together");
        ProviderDataEvidence.ShouldMatch(profile, messages);
        ProviderDataEvidence.ShouldListTheMediaOf(profile, messages);
        profile.MediaTypes.Should().NotContain(DtoMediaType.Dice, "the export writes a thrown die as an empty message");
    }

    [Fact]
    public async Task TheReactionsOfAnExport_NameOnlySomeOfThoseWhoReacted_AsItsProviderSays()
    {
        // Arrange
        var sink = new RecordingCorpusSink();
        var profile = (await OpenAsync()).Profile;

        // Act
        await TelegramExportReader.ReadAsync(TelegramExportJson.Stream(EveryKindOfMessage), sink, progress: null, TestContext.Current.CancellationToken);
        List<DtoReaction> reactions = [.. sink.Started.SelectMany(conversation => conversation.Messages).SelectMany(message => message.Reactions ?? [])];

        // Assert
        reactions.Should().Contain(reaction => reaction.Count > (reaction.ReactorUserIds ?? new List<string>()).Count, "the file counts a reaction it names no one for");
        profile.UnattributedReactions.Should().Contain("names only some of those who reacted")
            .And.NotContainAny(["cached", "fetching"], "an export is neither kept from an earlier load nor asked for more");
    }

    [Fact]
    public async Task TheMemberListOfAnExport_HasNoJoinDatesInvitersOrRanks_AsItsProviderSays()
    {
        // Arrange
        var provider = await FileImports.ImportedAsync(await OpenAsync(), new FileImportAuthProvider { Content = TelegramExportJson.Stream(EveryKindOfMessage) });

        // Act
        var roster = await provider.GetChatRoster(
            TeamId.ToString(CultureInfo.InvariantCulture), TestContext.Current.CancellationToken);

        // Assert
        roster.Users.Should().NotBeEmpty("those who wrote are still listed");
        ProviderDataEvidence.InRoster(roster.Participants).Should().Be(provider.Profile.Data.HasFlag(ProviderData.Roster));
        ProviderDataEvidence.InRosterJoins(roster.Participants).Should().Be(provider.Profile.Data.HasFlag(ProviderData.RosterJoins));
    }

    [Fact]
    public async Task TheChatsOfAnExport_GiveOnlyTheOwnersContacts_AsItsProviderSays()
    {
        // Arrange
        var provider = await OpenAsync();
        var export = TelegramExportJson.Full(string.Join(",",
            TelegramExportJson.Chat("saved_messages", TelegramExportJson.OwnerId, "Saved Messages",
                TelegramExportJson.Message(1, TelegramExportJson.OwnerId, "Olive Owner", TelegramExportJson.Text("a note"))),
            TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner",
                TelegramExportJson.Message(2, TelegramExportJson.PartnerId, "Pat Partner", TelegramExportJson.Text("hello")))));
        await provider.GetNextAuthProvider(
            new FileImportAuthProvider { Content = TelegramExportJson.Stream(export) }, TestContext.Current.CancellationToken);

        // Act
        var dialogs = (await provider.GetUserConversations(TestContext.Current.CancellationToken)).Dialogs;

        // Assert
        dialogs.Should().Contain(dialog => dialog.Recipient!.UserName == "olive", "the chat with oneself carries the owner's card");
        ProviderDataEvidence.InContacts(dialogs, TelegramExportJson.OwnerId.ToString(CultureInfo.InvariantCulture))
            .Should().Be(provider.Profile.Data.HasFlag(ProviderData.PeopleContacts));
    }

    [Fact]
    public async Task TheServiceNotificationsChatOfAnExport_GoesByTheIdItsProviderLists()
    {
        // Arrange
        const long serviceNotificationsId = 777000;
        var provider = await OpenAsync();
        var export = TelegramExportJson.Full(string.Join(",",
            TelegramExportJson.Chat("personal_chat", serviceNotificationsId, "Telegram",
                TelegramExportJson.Message(1, serviceNotificationsId, "Telegram", TelegramExportJson.Text("Login code: 12345"))),
            TelegramExportJson.Chat("personal_chat", TelegramExportJson.PartnerId, "Pat Partner",
                TelegramExportJson.Message(2, TelegramExportJson.PartnerId, "Pat Partner", TelegramExportJson.Text("hello")))));
        await provider.GetNextAuthProvider(
            new FileImportAuthProvider { Content = TelegramExportJson.Stream(export) }, TestContext.Current.CancellationToken);

        // Act
        var dialogs = (await provider.GetUserConversations(TestContext.Current.CancellationToken)).Dialogs;

        // Assert
        dialogs.Where(dialog => provider.Profile.ServiceAccountIds.Contains(dialog.Id!.Id))
            .Should().ContainSingle().Which.Recipient!.FullName.Should().Be("Telegram");
    }

    private static Task<TelegramExportDataProvider> OpenAsync() =>
        FileImports.OpenAsync(new TelegramExportDataProvider(new RecordingConversationProviderCache()));
}
